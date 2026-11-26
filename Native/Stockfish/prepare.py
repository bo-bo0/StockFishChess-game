import hashlib
import json
import pathlib
import sys
import tarfile
import urllib.request

root = pathlib.Path(__file__).resolve().parent
lock = json.loads((root / 'stockfish.lock.json').read_text())

def digest(path):
    with path.open('rb') as stream:
        return hashlib.file_digest(stream, 'sha256').hexdigest()

archive = root / 'stockfish-sf19-source.tar.gz'
if not archive.exists() or digest(archive) != lock['sourceArchiveSha256']:
    sys.exit('Pinned source archive missing or altered; restore it before building.')

network = root / 'networks' / lock['network']
network.parent.mkdir(exist_ok=True)
if not network.exists() or digest(network) != lock['networkSha256']:
    print('Retrieving official NNUE:', lock['networkUrl'], flush=True)
    temporary = network.with_suffix('.download')
    urllib.request.urlretrieve(lock['networkUrl'], temporary)
    if digest(temporary) != lock['networkSha256']:
        temporary.unlink()
        sys.exit('NNUE SHA256 mismatch')
    temporary.replace(network)

target = pathlib.Path(sys.argv[1]) if len(sys.argv) > 1 else root / 'upstream'
target.mkdir(parents=True, exist_ok=True)
with tarfile.open(archive) as source:
    source.extractall(target, filter='data')
print('Verified Stockfish', lock['version'], lock['commit'], 'and NNUE SHA256', lock['networkSha256'])
