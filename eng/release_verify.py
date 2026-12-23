"""Check release source shape only. Human/cohort authority belongs to the private controller."""
from pathlib import Path
import re
import sys

ROOT = Path(__file__).resolve().parents[1]


def release_version(ref, marker, changelog):
    """Reject main/PR/unauthorized branches and mismatched stable metadata without publishing."""
    match = re.fullmatch(r'refs/heads/releases/v((?:0|[1-9][0-9]*)\.(?:0|[1-9][0-9]*)\.(?:0|[1-9][0-9]*))', ref)
    if not match:
        raise ValueError('Read-only release verification requires a stable release branch.')
    version = match.group(1)
    lines = [line.strip() for line in marker.splitlines() if line.strip()]
    section = re.search(r'^## \[v' + re.escape(version) + r'\][^\n]*\n(.*?)(?=^## |\Z)',
                        changelog, re.MULTILINE | re.DOTALL)
    if lines != ['v' + version] or not section or not section.group(1).strip():
        raise ValueError('Release marker or populated changelog section does not match the selected branch.')
    return version


if __name__ == '__main__':
    print(release_version(sys.argv[1], (ROOT / '.release').read_text(), (ROOT / 'CHANGELOG.md').read_text()))
