#!/usr/bin/env python3
"""Input/ownership checks do not substitute for the live real-provider matrix."""
import importlib.util
import json
import pathlib
import tempfile
import unittest
from unittest import mock

MODULE = pathlib.Path(__file__).with_name('strict_local_probe.py')
spec = importlib.util.spec_from_file_location('strict_local', MODULE)
probe = importlib.util.module_from_spec(spec); spec.loader.exec_module(probe)


class FixtureTests(unittest.TestCase):
    def setUp(self):
        self.directory = tempfile.TemporaryDirectory(); self.addCleanup(self.directory.cleanup)
        self.path = pathlib.Path(self.directory.name) / 'fixture.json'
        self.config = {'issuer': 'https://provider.invalid', 'callback': 'https://callback.invalid/api/auth/oidc/callback',
                       'ca': __file__, 'apps': {'ADMIN': 'synthetic', 'PROBE_OTHER': 'synthetic'},
                       'admin': {'username': 'synthetic', 'password': 'synthetic'}, 'ordinary': {'username': 'synthetic', 'password': 'synthetic'}}
    def write(self):
        self.path.write_text(json.dumps(self.config)); self.path.chmod(0o600)
    def test_requires_explicit_inputs(self):
        with self.assertRaises(probe.Failure): probe.fixture(self.path)
        self.write()
        with mock.patch.object(probe.ssl, 'create_default_context'):
            self.assertEqual(self.config, probe.fixture(self.path))
    def test_rejects_loose_permissions_and_symlink(self):
        self.write(); self.path.chmod(0o644)
        with self.assertRaises(probe.Failure): probe.fixture(self.path)
        self.path.chmod(0o600); link = self.path.with_name('link'); link.symlink_to(self.path)
        with self.assertRaises(probe.Failure): probe.fixture(link)
    def test_each_required_key_fails_with_phase_only(self):
        for key in list(self.config):
            original = self.config.pop(key); self.write()
            with self.assertRaises(probe.Failure): probe.fixture(self.path)
            self.config[key] = original
    def test_requires_real_https_and_exact_callback(self):
        for key, value in [('issuer', 'http://provider.invalid'), ('callback', 'https://callback.invalid/other')]:
            original = self.config[key]; self.config[key] = value; self.write()
            with self.assertRaises(probe.Failure): probe.fixture(self.path)
            self.config[key] = original
    def test_proxy_preserves_signed_host_and_strips_only_owned_prefix(self):
        # The real object bytes/signature are checked by the live stage.
        upstream = mock.MagicMock()
        response = upstream.getresponse.return_value
        response.status = 200; response.read.return_value = b'fixture'
        server = probe.ObjectProxy('127.0.0.1:1', 'owned-bucket', 'owned-prefix', lambda *args, **kwargs: upstream)
        try:
            status, _, body = probe.oidc.request(probe.oidc.client(), server.url + '/owned-bucket/object?signature=synthetic')
            self.assertEqual((status, body), (200, b'fixture'))
            arguments = upstream.request.call_args
            self.assertEqual(arguments.args[1], '/owned-bucket/object?signature=synthetic')
            self.assertIn(str(server.server.server_port), arguments.kwargs['headers']['Host'])
            self.assertEqual(probe.oidc.request(probe.oidc.client(), server.url + '/foreign-bucket/object')[0], 404)
        finally: server.close()


if __name__ == '__main__': unittest.main()
