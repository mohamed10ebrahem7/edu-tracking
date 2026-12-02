#!/usr/bin/env python3
"""Translation helper for SharedResource.ar.resx (keys are the English text).

  python3 tools/i18n.py missing            list English keys used in the code with no Arabic yet
  python3 tools/i18n.py add FILE.tsv       merge "English<TAB>Arabic" lines into the resx (sorted)

Keys are collected exactly as TranslationCoverageTests does: T("...") and N("...") calls,
[Display(Name = "...")] and ErrorMessage = "..." in src/. Text built at runtime (enum names, statuses)
is listed in LocalizationTests instead.
"""
import html, re, sys, pathlib
import xml.etree.ElementTree as ET

ROOT = pathlib.Path(__file__).resolve().parent.parent
RESX = ROOT / "src/EduTracking.Application/Localization/SharedResource.ar.resx"
LIT = r'"((?:[^"\\]|\\.)*)"'
PATTERNS = [re.compile(r'\b[TN]\(\s*' + LIT + r'(?=\s*[,)])'), re.compile(r'\b(?:Display\(Name|ErrorMessage)\s*=\s*' + LIT)]

def unescape(s):
    return s.encode('utf-8').decode('unicode_escape').encode('latin-1').decode('utf-8') if '\\' in s else s

def used_keys():
    keys = {}
    for path in list((ROOT / "src").rglob("*.cs")) + list((ROOT / "src").rglob("*.cshtml")):
        if "/obj/" in str(path) or "/bin/" in str(path) or "/Migrations/" in str(path):
            continue
        text = path.read_text(encoding="utf-8")
        for pattern in PATTERNS:
            for m in pattern.finditer(text):
                keys.setdefault(unescape(m.group(1)), str(path.relative_to(ROOT)))
    return keys

def load():
    tree = ET.parse(RESX)
    return tree, {d.get("name"): d.find("value").text or "" for d in tree.getroot().findall("data")}

def save(entries):
    head = RESX.read_text(encoding="utf-8").split("<root>")[0]
    lines = [head + "<root>"]
    lines += [l for l in RESX.read_text(encoding="utf-8").splitlines() if "<resheader" in l]
    for k in sorted(entries, key=str.casefold):
        lines.append(f'  <data name="{html.escape(k, quote=True)}" xml:space="preserve"><value>{html.escape(entries[k], quote=False)}</value></data>')
    lines.append("</root>")
    RESX.write_text("\n".join(lines) + "\n", encoding="utf-8")

def main():
    cmd = sys.argv[1] if len(sys.argv) > 1 else "missing"
    _, entries = load()
    if cmd == "missing":
        for k, where in sorted(used_keys().items(), key=lambda kv: (kv[1], kv[0])):
            if k not in entries:
                print(f"{k}\t#{where}")
    elif cmd == "add":
        added = 0
        for f in sys.argv[2:]:
            for n, line in enumerate(pathlib.Path(f).read_text(encoding="utf-8").splitlines(), 1):
                if not line.strip() or line.startswith("#"):
                    continue
                parts = line.split("\t")
                if len(parts) < 2 or not parts[1].strip():
                    sys.exit(f"{f}:{n}: expected English<TAB>Arabic")
                en, ar = parts[0], parts[1].strip()
                if en in entries and entries[en] != ar:
                    print(f"replacing: {en!r}: {entries[en]!r} -> {ar!r}")
                added += en not in entries
                entries[en] = ar
        save(entries)
        print(f"{added} new, {len(entries)} total")
    else:
        sys.exit(__doc__)

if __name__ == "__main__":
    main()
