import os
import shutil
import sys
import tempfile
import unittest

ROOT = os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
sys.path.insert(0, os.path.join(ROOT, "tools"))
import engine_update as e  # noqa: E402


class Versions(unittest.TestCase):
    def test_newest_is_by_number_and_stable(self):
        self.assertEqual(e.newest(["99.2.90", "158.0.70", "158.0.120", "159.0.10-pre01"]), "158.0.120")

    def test_every_package_must_have_it(self):
        self.assertEqual(e.newest_in_all([["158.0.70", "159.0.20"], ["158.0.70"]]), "158.0.70")

    def test_next(self):
        self.assertEqual(e.next_version("3.3.9"), "3.3.10")

    def test_newer(self):
        self.assertTrue(e.is_newer("158.0.120", "158.0.70"))
        self.assertFalse(e.is_newer("158.0.70", "158.0.70"))
        self.assertFalse(e.is_newer("157.0.70", "158.0.70"))
        self.assertTrue(e.is_newer("158.0.70", "*"))


class Files(unittest.TestCase):
    def setUp(self):
        self.old = os.getcwd()
        self.dir = tempfile.mkdtemp()
        for p in list(e.VERSION_IN) + [e.PROPS]:
            os.makedirs(os.path.join(self.dir, os.path.dirname(p)), exist_ok=True)
            shutil.copy(os.path.join(ROOT, p), os.path.join(self.dir, p))
        os.chdir(self.dir)

    def tearDown(self):
        os.chdir(self.old)
        shutil.rmtree(self.dir)

    def test_apply_changes_the_numbers_and_nothing_else(self):
        before = {p: e.read(p) for p in list(e.VERSION_IN) + [e.PROPS]}
        was, engine = e.code_version(), e.pinned(before[e.PROPS])
        e.main(["apply", "999.0.10", "9.8.7"])
        self.assertEqual(e.pinned(e.read(e.PROPS)), "999.0.10")
        for p, text in before.items():
            self.assertEqual(e.read(p).replace("999.0.10", engine).replace("9.8.7", was), text, p)

    def test_main_never_goes_back(self):
        e.main(["apply", "999.0.10", "9.8.7"])
        e.main(["main", "158.0.70", "3.3.1"])
        self.assertEqual((e.pinned(e.read(e.PROPS)), e.code_version()), ("999.0.10", "9.8.7"))
        e.main(["main", "999.0.20", "3.3.1"])
        self.assertEqual((e.pinned(e.read(e.PROPS)), e.code_version()), ("999.0.20", "9.8.7"))


if __name__ == "__main__":
    unittest.main()
