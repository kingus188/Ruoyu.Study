"""Install Ruoyu in the current user's private WorkBuddy profile (Python 3.9+)."""
import argparse
import http.client
import json
import os
from pathlib import Path
import re
import sys
import tempfile
import time
from urllib.parse import urlsplit


class InstallError(Exception):
    pass


class Portal:
    def __init__(self, origin):
        url = urlsplit(origin)
        if (url.scheme != 'https' or not url.hostname or url.username is not None
                or url.path not in ('', '/') or url.query or url.fragment or '\\' in origin):
            raise InstallError('Expected a trusted HTTPS origin without credentials or path.')
        self.host = url.netloc
        self.origin = 'https://' + self.host
        self.endpoint = self.origin + '/mcp'

    def post(self, path, payload=None, headers=None):
        connection = http.client.HTTPSConnection(self.host, timeout=20)
        try:
            body = None if payload is None else json.dumps(payload).encode()
            connection.request('POST', path, body, {'Content-Type': 'application/json', **(headers or {})})
            response = connection.getresponse()
            if response.status != 200:
                return response.status, None
            raw = response.read(1048576).decode('utf-8-sig')
            if response.headers.get_content_type() == 'text/event-stream':
                raw = next((line[5:] for line in raw.splitlines() if line.startswith('data:') and '"id"' in line), '')
            return 200, json.loads(raw)
        finally:
            connection.close()

    def pair(self):
        start = time.monotonic()
        status, pair = self.post('/api/mcp/device')
        if status != 200:
            raise InstallError(f'Device request failed: HTTP {status}')
        code = pair['code']
        if not re.fullmatch('[A-F0-9]{12}', code):
            raise InstallError('Invalid pairing code.')
        print(f'配对码 {code}  请本人在 5 分钟内授权 {self.origin}/mcp/authorize', flush=True)
        deadline = start + min(300, pair['expiresIn'])
        interval = max(5, pair['interval'])
        while time.monotonic() + interval < deadline:
            time.sleep(interval)
            if time.monotonic() >= deadline:
                break
            status, result = self.post('/api/mcp/token', {'code': code, 'device': pair['device']})
            if status == 200:
                return result
            if status != 202:
                raise InstallError(f'Token request failed: HTTP {status}')
        raise InstallError('Pairing expired. Request a new code only when ready.')

    def verify(self, authorization):
        headers = {'Accept': 'application/json, text/event-stream'}
        headers['Authorization'] = authorization

        def rpc(method, params, request_id=None):
            message = {'jsonrpc': '2.0', 'method': method, 'params': params}
            if request_id is not None:
                message['id'] = request_id
            status, response = self.post('/mcp', message, headers)
            if status == 401 and method == 'initialize':
                return None
            if request_id is None and status == 202:
                return None
            if status != 200 or response.get('id') != request_id or 'result' not in response:
                raise InstallError(f'{method} failed: HTTP {status}')
            return response['result']

        info = rpc('initialize', {'protocolVersion': '2025-11-25', 'capabilities': {},
                                  'clientInfo': {'name': 'ruoyu-installer', 'version': '1.0'}}, 1)
        if info is None:
            return None
        if info['serverInfo']['name'] != 'ruoyu':
            raise InstallError('Unexpected MCP server.')
        headers['MCP-Protocol-Version'] = info['protocolVersion']
        rpc('notifications/initialized', {})
        return sorted(tool['name'] for tool in rpc('tools/list', {}, 2)['tools'])


def read_config(path):
    if path.is_symlink() or path.parent.is_symlink():
        raise InstallError('Use a private WorkBuddy profile without symbolic links.')
    return path.read_bytes() if path.exists() else None


def save_config(path, previous, config):
    file = tempfile.NamedTemporaryFile(dir=path.parent, delete=False, mode='w', encoding='utf-8')
    temp = Path(file.name)
    try:
        with file:
            json.dump(config, file, ensure_ascii=False, indent=2)
            file.write('\n')
        if read_config(path) != previous:
            raise InstallError('WorkBuddy settings changed during pairing. No changes saved.')
        os.replace(temp, path)
    finally:
        temp.unlink(missing_ok=True)


def install(portal, path):
    previous = read_config(path)
    config = json.loads(previous) if previous is not None else {}
    servers = config.setdefault('mcpServers', {})
    if not isinstance(servers, dict):
        raise InstallError('Invalid mcpServers configuration.')
    if 'ruoyu' in servers:
        server = servers['ruoyu']
        if (server.get('url') != portal.endpoint or server.get('type') != 'streamableHttp'
                or server.get('disabled') or set(server.get('headers', {})) != {'Authorization'}):
            raise InstallError('Conflicting ruoyu configuration. Review it in WorkBuddy.')
        auth = server['headers']['Authorization']
        if not re.fullmatch('Bearer rmcp_[A-F0-9]{64}', auth):
            raise InstallError('Existing credentials are managed separately.')
        tools = portal.verify(auth)
        if tools:
            print('已有连接验证通过，工具数量', len(tools))
            return
    else:
        server = {'type': 'streamableHttp', 'url': portal.endpoint}
        servers['ruoyu'] = server
    result = portal.pair()
    try:
        auth = 'Bearer ' + result['token']
        tools = portal.verify(auth)
        if not tools or tools != sorted(result['tools']):
            raise InstallError('The tool list differs from the approved scope.')
        server['headers'] = {'Authorization': auth}
        save_config(path, previous, config)
    except Exception:
        print('配置未完成，请在授权页撤销本次授权。', file=sys.stderr)
        raise
    print('已写入 WorkBuddy 用户配置，服务端验证通过，工具数量', len(tools))
    print('请在 WorkBuddy 重新加载 MCP 或重启客户端，确认 ruoyu 的工具已加载。')


if __name__ == '__main__':
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--origin', required=True)
    args = parser.parse_args()
    try:
        profile = Path.home() / '.workbuddy'
        if not profile.is_dir():
            raise InstallError('WorkBuddy profile missing. Open WorkBuddy MCP settings first.')
        install(Portal(args.origin), profile / 'mcp.json')
    except InstallError as error:
        sys.exit(str(error))
    except Exception as error:
        sys.exit('Installation stopped: ' + type(error).__name__)
