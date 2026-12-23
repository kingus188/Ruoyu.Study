"""Run: STUDENT_SCAN_TEST_CONNECTION='Host=/tmp/...;Username=verify;Database=postgres' python3 run.py /path/to/ai-tutor /path/to/Ruoyu.Study.Student.Domain.Tests.dll

Needs an owned local PostgreSQL 15 socket, restored .NET test projects and installed Node dependencies.
No remote restore, persistent credentials or model provider. Temporary source copies are removed on exit.
"""
import base64
from contextlib import ExitStack, closing
import os
from pathlib import Path
import re
import secrets
import signal
import sqlite3
import subprocess
import sys
import tempfile
import time
from collections.abc import Sequence
from typing import cast
import uuid

HERE = Path(__file__).resolve().parent
STUDY = HERE.parents[3]
PROJECTS = {
    'portal': STUDY/'src/user_portal/backend/Tests/WebApi.Tests.csproj',
}
PNG = 'iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAIAAACQd1PeAAAADElEQVR4nGP4z8AAAAMBAQDJ/pLvAAAAAElFTkSuQmCC'


def check_sqlite(directory: Path, *, writer_closed: bool) -> dict[str, int]:
    ids = {str(uuid.UUID(value)) for value in (directory/'chats-done').read_text().splitlines()}
    assert len(ids) == 2
    reference = 'original:' + str(uuid.UUID((directory/'image-id').read_text()))
    # Immutable is only safe after the Node writer has closed/checkpointed its WAL.
    uri = (directory/'agent.sqlite').as_uri() + ('?immutable=1' if writer_closed else '?mode=ro')
    with closing(sqlite3.connect(uri, uri=True)) as db:
        counts: dict[str, int] = {}
        raw_markers = (PNG.encode(), base64.b64decode(PNG), b'data:image/png;base64,')
        assert set(db.execute('SELECT id, deleted_at IS NOT NULL FROM agent_conversations')) == {(id_, False) for id_ in ids}
        assert set(db.execute('SELECT conversation_id,image FROM agent_messages WHERE image IS NOT NULL')) == {(id_, reference) for id_ in ids}
        for table, field in [('agent_executions','request'), ('agent_durable_commits','writes')]:
            query = f'SELECT DISTINCT conversation_id FROM {table} WHERE instr({field}, ?) > 0'
            assert set(db.execute(query, (reference,))) == {(id_,) for id_ in ids}, table
        # sqlite3's default row factory returns tuples; validate the projected values at this boundary.
        for (table,) in cast('Sequence[tuple[object]]', db.execute("SELECT name FROM sqlite_master WHERE type='table'").fetchall()):
            if not isinstance(table, str) or not table:
                raise ValueError('Invalid SQLite catalog entry')
            cursor = db.execute('SELECT * FROM "'+table.replace('"','""')+'"')
            row_count = 0
            for row in cast('Sequence[tuple[object, ...]]', cursor.fetchall()):
                row_count += 1
                for field in row:
                    if isinstance(field, str):
                        value = field.encode()
                    elif isinstance(field, bytes):
                        value = field
                    elif field is None or isinstance(field, (int, float)):
                        continue
                    else:
                        raise TypeError(f'Unexpected SQLite value type in {table}')
                    assert not any(marker in value for marker in raw_markers), table
            if table in ('agent_messages','agent_executions','agent_durable_commits'):
                counts[table] = row_count
        assert len(counts) == 3
        return counts


def stop(process: subprocess.Popen[bytes]) -> None:
    # A failed test runner can exit while its testhost is still in the process group.
    try:
        os.killpg(process.pid, signal.SIGTERM)
    except ProcessLookupError:
        _ = process.wait()
        return
    try:
        _ = process.wait(5)
    except subprocess.TimeoutExpired:
        try:
            os.killpg(process.pid, signal.SIGKILL)
        except ProcessLookupError:
            pass  # The process exited between wait() and killpg().
        _ = process.wait()


def run(ai: Path, studia_tests: Path) -> None:
    if not studia_tests.is_file():
        raise ValueError('Provide the built Studia test assembly for the shared-originals probe.')
    conn = os.environ.get('STUDENT_SCAN_TEST_CONNECTION','')
    if not re.fullmatch(r'Host=/[^;,\s]+;Username=[\w.-]+;Database=postgres', conn):
        raise ValueError('Use only the documented local Unix-socket connection form.')
    with ExitStack() as stack:
        d = Path(stack.enter_context(tempfile.TemporaryDirectory(prefix='shared42-integration-')))
        for name, folder in [('Shared42IntegratedProbe.ts', ai/'apps/server/test/fixtures'),
                             ('Shared42IntegratedProbePortal.cs', PROJECTS['portal'].parent)]:
            dest = folder/name
            with dest.open('xb') as file:  # never overwrite someone else's probe
                _ = stack.callback(dest.unlink, missing_ok=True)
                _ = file.write((HERE/name).read_bytes())
        key = secrets.token_hex(32)
        env = {**os.environ, 'SHARED42_DIR':str(d), 'SHARED42_STUDENT':str(uuid.uuid4()), 'SHARED42_PORTAL_KEY':key,
               'NO_PROXY':'127.0.0.1,localhost', 'no_proxy':'127.0.0.1,localhost', 'DOTNET_CLI_TELEMETRY_OPTOUT':'1'}
        for name, project in PROJECTS.items():
            _ = subprocess.run(['dotnet','build',project,'--no-restore','-o',d/name,'-v','q'], cwd=STUDY, env=env, check=True)
        _ = (d/'image').write_text(PNG)
        jobs: dict[str, subprocess.Popen[bytes]] = {}

        def launch(name: str, cmd: Sequence[str | Path], cwd: Path) -> None:
            log = stack.enter_context((d/(name+'.log')).open('wb'))
            jobs[name] = subprocess.Popen(cmd,cwd=cwd,env=env,stdout=log,stderr=subprocess.STDOUT,start_new_session=True)
            _ = stack.callback(stop, jobs[name])

        try:
            launch('student', ['dotnet', 'vstest', studia_tests, '--TestCaseFilter:FullyQualifiedName~Shared42IntegratedProbeStudent'], studia_tests.parent)
            launch('node',['node','--import','tsx','apps/server/test/fixtures/Shared42IntegratedProbe.ts'],ai)
            for name, project in PROJECTS.items():
                launch(name,['dotnet','test',project,'--no-build','--no-restore','-o',d/name,'--filter',
                             'FullyQualifiedName~Shared42IntegratedProbe','--logger','console;verbosity=normal'],STUDY)
            deadline = time.monotonic() + 120
            while time.monotonic() < deadline:
                status = {name:job.poll() for name,job in jobs.items()}
                if any(rc is not None and (name=='node' or rc!=0) for name,rc in status.items()):
                    raise RuntimeError(f'Unexpected process exit: {status}')
                if (d/'storage-ready').exists() and not (d/'sqlite-chats-ok').exists():
                    print('PASS: 2 chats restored, 2 chat holds, 1 file, 0 uploads; SQLite reference-only rows:',
                          check_sqlite(d, writer_closed=False), flush=True)
                    (d/'sqlite-chats-ok').touch()
                if status['portal'] == status['student'] == 0:
                    break
                time.sleep(.1)
            else:
                raise TimeoutError('Cross-service probe timed out')
            assert all((d/x).exists() for x in ('portal-done','student-done','sqlite-chats-ok'))
            stop(jobs['node'])
            rows = check_sqlite(d, writer_closed=True)
            print('PASS: live chat capability and model save_mistake rejected; legacy Student writes absent;',
                  'after rollout withdrawal and rejected deletion: 2 visible chats, Emenda JWT holder reads identical bytes,',
                  '1 file, 0 upload records; model calls:', (d/'model-count').read_text(), '; SQLite rows:', rows)
        except BaseException:
            (d/'abort').touch()
            for name, job in jobs.items():
                if name != 'node' and job.poll() is None:
                    try: _ = job.wait(timeout=5)  # let the Student fixture tear down its disposable DB
                    except subprocess.TimeoutExpired: pass
                lines = (d/(name+'.log')).read_text(errors='replace').replace(key,'[redacted]').splitlines()
                print(name, '\n'.join(line[:400] for line in lines[-20:] if not re.search('Bearer|Token|Authorization|PortalKey',line,re.I)))
            raise


if __name__ == '__main__':
    if len(sys.argv)!=3 or not __debug__:
        sys.exit('Usage: python3 run.py /path/to/ai-tutor /path/to/Ruoyu.Study.Student.Domain.Tests.dll (assertions required)')
    run(Path(sys.argv[1]).resolve(), Path(sys.argv[2]).resolve())
