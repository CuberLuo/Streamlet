"""Check the shared desktop and Python dictionaries without fetching media."""

from collections import Counter
from itertools import chain
import json
from pathlib import Path
import re
from runpy import run_path
from shutil import copyfile
from string import Formatter
from tempfile import TemporaryDirectory
from types import SimpleNamespace

SRC = Path(__file__).resolve().parents[1] / "src"
WORKER = SRC / "worker"
LOCALES = SRC / "locales"
LANGUAGES = {"zh-CN", "zh-TW", "en"}


def load_worker(directory):
    return SimpleNamespace(**run_path(str(directory / "localize.py")))


def referenced_keys():
    direct = re.compile(r"""\b(?:Locale\.Text|tr)\s*\(\s*['"]([\w.]+)['"]""")
    # Edition choices, input errors, phases and track names are passed as keys.
    indirect = re.compile(
        r"""['"]((?:edition|input|range|resume|status|track|worker)\.\w+)['"]"""
    )
    keys = set()
    for file in chain(SRC.rglob("*.cs"), WORKER.rglob("*.py")):
        text = file.read_text(encoding="utf-8")
        keys.update(direct.findall(text))
        keys.update(indirect.findall(text))
    return keys


def unique(pairs):
    result = dict(pairs)
    assert len(pairs) == len(result), "Duplicate translation key"
    return result


def fields(message):
    return Counter(
        slot for _, slot, _, _ in Formatter().parse(message) if slot is not None
    )


def check_deployment(docs):
    # RuntimeDeployment extracts scripts and dictionaries into one directory.
    with TemporaryDirectory() as directory:
        root = Path(directory)
        copyfile(WORKER / "localize.py", root / "localize.py")
        for code in LANGUAGES:
            copyfile(LOCALES / f"{code}.json", root / f"{code}.json")
        deployed = load_worker(root)
        for code, messages in docs.items():
            deployed.select(code)
            assert deployed.tr("nav.settings") == messages["nav.settings"], code

        # Simulate a translation missing an entry in a deployed dictionary.
        english = docs["en"].copy()
        del english["nav.settings"]
        (root / "en.json").write_text(json.dumps(english), encoding="utf-8")
        deployed.select("en")
        assert deployed.tr("nav.settings") == docs["zh-CN"]["nav.settings"]
        assert deployed.tr("nav.help") == english["nav.help"]


def check():
    localize = load_worker(WORKER)
    docs = {
        file.stem: json.loads(
            file.read_text(encoding="utf-8"), object_pairs_hook=unique
        )
        for file in LOCALES.glob("*.json")
    }
    assert set(docs) == set(localize.LANGUAGES) == LANGUAGES
    reference = docs["zh-CN"]
    used = referenced_keys()
    assert not used - reference.keys(), (
        "Missing keys",
        sorted(used - reference.keys()),
    )
    assert not reference.keys() - used, ("Unused keys", sorted(reference.keys() - used))
    placeholders = {key: fields(message) for key, message in reference.items()}
    for code, messages in docs.items():
        assert messages.keys() == reference.keys(), (
            code,
            messages.keys() ^ reference.keys(),
        )
        localize.select(code)
        for key, message in messages.items():
            assert isinstance(message, str) and message.strip(), (code, key)
            assert fields(message) == placeholders[key], (code, key)
            args = range(len(placeholders[key]))
            assert localize.tr(key, *args) == message.format(*args), (code, key)
            if code == "en":
                assert not re.search(r"[\u4e00-\u9fff]", message), key
        print(f"{code}: {len(messages)} messages OK")
    for code in ("unsupported", None, ""):
        localize.select(code)
        assert localize.tr("nav.settings") == "设置"
    assert localize.tr("unavailable.key") == "unavailable.key"
    check_deployment(docs)


if __name__ == "__main__":
    check()
