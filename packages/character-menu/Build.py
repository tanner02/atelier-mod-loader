"""Build the data-only Character Menu package. Python 3, no dependencies."""
import argparse
import hashlib
import json
from pathlib import Path
import zipfile

here = Path(__file__).resolve().parent
repo = here.parent.parent
support = repo / 'src/AtelierModLoader/support'

def digest(path):
    with path.open('rb') as stream:
        return hashlib.file_digest(stream, 'sha256').hexdigest()

def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--field-package', type=Path, help='Existing compatible ZIP to supply field assets')
    parser.add_argument('--output', type=Path, required=True)
    args = parser.parse_args()
    entries = []
    for name in ('build.json', 'payload-manifest.json'):
        entries.append(('mod/' + name, support / name))
    entries.append(('mod/mod-options.json', here / 'mod-options.json'))
    manifests = list((here / 'combat').rglob('manifest.json'))
    assert len(manifests) == 22, 'Expected all 22 combat configurations'
    expected = set()
    for manifest in manifests:
        expected.add(manifest)
        data = json.loads(manifest.read_text())
        for item in data['files']:
            asset = manifest.parent / 'files' / item['path']
            assert asset.resolve().is_relative_to((here / 'combat').resolve())
            assert digest(asset) == item['sha256'], asset
            expected.add(asset)
    assert expected == set(p for p in (here / 'combat').rglob('*') if p.is_file()), 'Unexpected combat files'
    entries.extend(('mod/combat/' + p.relative_to(here / 'combat').as_posix(), p) for p in sorted(expected))
    field_manifest = json.loads((support / 'payload-manifest.json').read_text())
    sources = {item.get('source') or item['path']: item['sha256'] for item in field_manifest}
    args.output.parent.mkdir(parents=True, exist_ok=True)
    temporary = args.output.with_suffix('.zip.pending')
    try:
        with zipfile.ZipFile(temporary, 'w', compression=zipfile.ZIP_DEFLATED, compresslevel=9) as output:
            for name, path in entries:
                output.write(path, name)
            if args.field_package:
                with zipfile.ZipFile(args.field_package) as source:
                    for name, sha in sorted(sources.items()):
                        payload = source.read('mod/payload/' + name)
                        assert hashlib.sha256(payload).hexdigest() == sha, name
                        output.writestr('mod/payload/' + name, payload)
            else:
                for name, sha in sorted(sources.items()):
                    path = here / 'field' / name
                    assert path.resolve().is_relative_to((here / 'field').resolve()) and digest(path) == sha, name
                    output.write(path, 'mod/payload/' + name)
        with zipfile.ZipFile(temporary) as verify:
            assert verify.testzip() is None
            assert not any(Path(n).suffix.lower() in ('.exe', '.dll', '.cmd', '.bat', '.ps1') for n in verify.namelist())
        temporary.replace(args.output)
    finally:
        temporary.unlink(missing_ok=True)
    print(json.dumps({'archive': str(args.output), 'bytes': args.output.stat().st_size, 'sha256': digest(args.output), 'combat_files': len(expected), 'field_files': len(sources)}))

if __name__ == '__main__':
    main()
