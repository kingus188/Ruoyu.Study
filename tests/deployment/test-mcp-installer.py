import hashlib
import json
from pathlib import Path
import sys
import tempfile
import unittest
from unittest.mock import Mock

MCP = Path(__file__).resolve().parents[2] / 'src/user_portal/frontend/public/mcp'
sys.path.insert(0, str(MCP))
import install


class InstallerTests(unittest.TestCase):
    def setUp(self):
        folder = tempfile.TemporaryDirectory()
        self.addCleanup(folder.cleanup)
        self.path = Path(folder.name) / 'mcp.json'
        self.path.write_text('{"mcpServers":{"other":{}},"setting":1}')
        self.portal = install.Portal('https://portal.example:8443')
        self.portal.pair = Mock(return_value={'token': 'rmcp_' + 'A' * 64, 'tools': ['mistake_summary']})
        self.portal.verify = Mock(return_value=['mistake_summary'])

    def test_setup_hash_and_routes(self):
        html = (MCP / 'setup.html').read_text().split('<script>')[0]
        self.assertIn(hashlib.sha256((MCP / 'install.py').read_bytes()).hexdigest(), html)
        for path in ['/mcp/authorize', '/mcp/install.py', '/api/mcp/device', '/api/mcp/token']:
            self.assertIn(path, html)

    def test_preserve_and_reuse(self):
        install.install(self.portal, self.path)
        install.install(self.portal, self.path)
        self.portal.pair.assert_called_once()
        config = json.loads(self.path.read_bytes())
        self.assertEqual(1, config['setting'])
        self.assertEqual({}, config['mcpServers']['other'])
        self.assertEqual('https://portal.example:8443/mcp', config['mcpServers']['ruoyu']['url'])
        self.assertEqual(0o600, self.path.stat().st_mode & 0o777)

    def test_no_write_on_unexpected_scope_or_concurrent_edit(self):
        before = self.path.read_bytes()
        self.portal.verify.return_value = ['list_mistakes']
        with self.assertRaises(install.InstallError):
            install.install(self.portal, self.path)
        self.assertEqual(before, self.path.read_bytes())

        def edit(_):
            self.path.write_text('{}')
            return ['mistake_summary']

        self.portal.verify.side_effect = edit
        with self.assertRaises(install.InstallError):
            install.install(self.portal, self.path)
        self.assertEqual('{}', self.path.read_text())

    def test_conflict_stops_before_pairing(self):
        self.path.write_text('{"mcpServers":{"ruoyu":{"url":"https://other.example/mcp"}}}')
        with self.assertRaises(install.InstallError):
            install.install(self.portal, self.path)
        self.portal.pair.assert_not_called()
        self.portal.verify.assert_not_called()


if __name__ == '__main__':
    unittest.main()
