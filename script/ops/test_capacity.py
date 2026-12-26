"""Offline tests for the single-host capacity tools."""
import json
from pathlib import Path
import unittest
from unittest.mock import patch

import postgres_budget as pg
import seaweed_vacuum as sw


class PoolTests(unittest.TestCase):
    def setUp(self):
        self.profile = json.loads(Path(__file__).with_name("postgres_budget.example.json").read_text())
        self.service = self.profile["services"]["Quaestura"]

    def test_simultaneous_rollout(self):
        result = pg.plan(self.profile)
        self.assertEqual((42, 84, 1), (result["normal"], result["rollout"], result["spare"]))
        self.assertEqual(6, result["services"]["Quaestura"]["settings"]["Database__Pool__MaximumSize"])
        self.assertIn("merge_into", result["services"]["Emenda"]["settings"])

    def test_idle_settings_are_private_and_optional(self):
        result = pg.plan(self.profile)["services"]
        self.assertEqual(60, result["Quaestura"]["settings"]["Database__Pool__IdleLifetimeSeconds"])
        self.assertEqual(5, result["Quaestura"]["settings"]["Database__Pool__PruningIntervalSeconds"])
        self.assertNotIn("Database__Pool__IdleLifetimeSeconds", result["Studia"]["settings"])
        self.profile["services"]["Emenda"]["idle"] = self.service.pop("idle")
        settings = pg.plan(self.profile)["services"]
        self.assertNotIn("Database__Pool__IdleLifetimeSeconds", settings["Quaestura"]["settings"])
        self.assertIn(";Connection Idle Lifetime=60;Connection Pruning Interval=5",
                      settings["Emenda"]["settings"]["options"])

    def test_invalid_idle_policy_fails_closed(self):
        for invalid in (None, {}, {"lifetime_seconds": 10},
                        {"lifetime_seconds": 4, "prune_seconds": 5},
                        {"lifetime_seconds": True, "prune_seconds": 1},
                        {"lifetime_seconds": 10, "prune_seconds": 0}):
            with self.subTest(policy=invalid), self.assertRaises(ValueError):
                self.service["idle"] = invalid
                pg.plan(self.profile)

    def test_replica_and_pool_multipliers(self):
        for field in ("replicas", "pools", "surge"):
            with self.subTest(field=field), patch.dict(self.service, {field: 2}):
                with self.assertRaisesRegex(ValueError, "Rollout"):
                    pg.plan(self.profile)

    def test_combined_role_limit(self):
        self.profile["roles"]["shared"] = 83
        with self.assertRaisesRegex(ValueError, "role"):
            pg.plan(self.profile)

    def test_invalid_values(self):
        for field, value in (("pooling", False), ("replicas", True), ("maximum", 0),
                             ("minimum", 7), ("surge", -1), ("typo", 10)):
            with self.subTest(field=field), patch.dict(self.service, {field: value}):
                with self.assertRaises(ValueError):
                    pg.plan(self.profile)

    def test_incomplete_or_duplicate(self):
        del self.profile["services"]["Emenda"]
        with self.assertRaises(ValueError):
            pg.plan(self.profile)
        with self.assertRaises(ValueError):
            pg.unique([("maximum", 6), ("maximum", 7)])


LISTING = """Topology volumeSizeLimit:1024 MB hdd(volume:2/32 active:2 free:30 remote:0)
  DataNode localhost:8080 hdd(volume:2/32 active:2 free:30 remote:0)
  volume Id:1, Size:100, ReplicaPlacement:000, Collection:photos, Ttl:, DeletedByteCount:60, ReadOnly:false
  volume Id:2, Size:100, ReplicaPlacement:000, Collection:other, Ttl:, DeletedByteCount:50, ReadOnly:false
"""


class VolumeTests(unittest.TestCase):
    def test_scope(self):
        self.assertEqual({1: {"bytes": 100, "deleted": 60}}, sw.inventory(LISTING, "photos"))

    def test_invalid_topology(self):
        for old, new in (("000", "001"), ("Id:2", "Id:1"), ("remote:0", "remote:1"),
                         ("2/32", "3/32"), ("false", "true"), ("Ttl:,", "Ttl:1d,")):
            with self.subTest(change=new), self.assertRaises(ValueError):
                sw.inventory(LISTING.replace(old, new), "photos")

    def test_reject_patterns_and_commands(self):
        for name in ("*", "photos\nunlock", "", "-collection", "../photos", "missing"):
            with self.subTest(name=name), self.assertRaises(ValueError):
                sw.inventory(LISTING, name)

    def test_space_and_threshold(self):
        row = sw.inventory(LISTING, "photos")[1]
        sw.validate(row, 100, 210, 10, 30)
        for actual, free, pct in ((99, 210, 30), (100, 209, 30), (100, 210, 60)):
            with self.assertRaises(ValueError):
                sw.validate(row, actual, free, 10, pct)

    @patch("seaweed_vacuum.shell", return_value=LISTING)
    def test_foreign_volume_is_rejected_before_mutation(self, shell):
        with patch("sys.argv", ["vacuum", "photos", "--apply", "2"]), patch("builtins.print"):
            with patch("sys.stderr"), self.assertRaises(SystemExit):
                sw.main()
        shell.assert_called_once()

    @patch("seaweed_vacuum.time.sleep")
    @patch("seaweed_vacuum.file_size", side_effect=[100, 40])
    @patch("seaweed_vacuum.shutil.disk_usage")
    @patch("seaweed_vacuum.shell", return_value=LISTING)
    def test_apply_locks_and_names_one_volume(self, shell, disk, size, sleep):
        disk.return_value.free = 10 * sw.GIB
        with patch("sys.argv", ["vacuum", "photos", "--apply", "1"]), patch("builtins.print"):
            sw.main()
        self.assertEqual(2, shell.call_count)
        self.assertEqual("lock\nvolume.vacuum -collection=photos -volumeId=1 "
                         "-garbageThreshold=0.30\nunlock", shell.call_args.args[1])

    @patch("seaweed_vacuum.shell", return_value=LISTING)
    def test_default_never_compacts(self, shell):
        with patch("sys.argv", ["vacuum", "photos"]), patch("builtins.print"):
            sw.main()
        shell.assert_called_once()
        self.assertEqual("volume.list", shell.call_args.args[1])


if __name__ == "__main__":
    unittest.main()
