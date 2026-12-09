"""Verify test-unlock isolation in the two built IL2CPP Android players."""

from pathlib import Path
from zipfile import ZipFile


def verify(apk: Path, test_unlock: bool) -> None:
    with ZipFile(apk) as archive:
        metadata = archive.read("assets/bin/Data/Managed/Metadata/global-metadata.dat")
    if b"SignalHunterApp" not in metadata:
        raise ValueError(f"{apk.name} does not contain Signal Hunter")
    for marker in (b"TryUnlockTestMenu", b"TestUnlocked", b"PrepareTestInstall", b"test-install:", b"test-codex:"):
        if (marker in metadata) != test_unlock:
            raise ValueError(f"{apk.name} has unexpected test-unlock metadata for {marker!r}")
    print(f"{apk.name}: test unlock {'enabled' if test_unlock else 'excluded'}")


if __name__ == "__main__":
    builds = Path(__file__).resolve().parents[2] / "Builds" / "Android"
    verify(builds / "SignalHunter.apk", False)
    verify(builds / "SignalHunter-test.apk", True)
