"""The boundary check from chapter 12, as a test. It reads every file's imports and fails if a module
reaches past another module's api.py. Run it on every build, and the layout can't quietly rot."""
import ast
from pathlib import Path

SHOP = Path(__file__).parent.parent / "shop"
SHARED = {"platform"}


def imports_of(path):
    for node in ast.walk(ast.parse(path.read_text())):
        if isinstance(node, ast.ImportFrom) and node.module and node.module.startswith("shop."):
            yield node.module


def crossings():
    found = []
    for path in SHOP.rglob("*.py"):
        parts = path.relative_to(SHOP).parts
        if len(parts) < 2:
            continue
        owner = parts[0]
        for imported in imports_of(path):
            target = imported.split(".")
            if target[1] in SHARED or target[1] == owner:
                continue
            if target[2:] != ["api"] and len(target) != 2:
                found.append(f"{'/'.join(parts)} imports {imported}")
    return found


def test_modules_only_use_each_others_interfaces():
    assert crossings() == []
