"""Prepare the pinned offline assets before dotnet publish (Python 3)."""
import hashlib
import io
from pathlib import Path
import shutil
import tarfile
import urllib.request

cache = Path(__file__).parent / "cache"
cache.mkdir(exist_ok=True)
model_url = ("https://huggingface.co/bartowski/SmolLM2-135M-Instruct-GGUF/resolve/"
             "09816acd5d99df7be770d85ea30822623dab342c/SmolLM2-135M-Instruct-Q4_K_M.gguf")
package_url = "https://registry.npmjs.org/@wllama/wllama/-/wllama-2.3.7.tgz"
assets = {
    "default.gguf": (None, "2e8040ceae7815abe0dcb3540b9995eaa1fa0d2ca9e797d0a635ae4433c68c2d"),
    "runtime.js": ("package/esm/index.min.js", "29e4320f49c2d7a5b55233146d80f32a0b92443d8594fa88f06efa72f18238fa"),
    "wllama.wasm": ("package/esm/single-thread/wllama.wasm", "529c780d43cb57cb9ac7ef4c42e16463afb0b2dec4ecaae9a6df8179c435fd71"),
    "wllama-LICENSE": ("package/LICENCE", "5866e3bd7e3cbd3f7c8bea6efd8a1e7fa7cc8de68c30f428aff7c6584a0fb720"),
}

def digest(file):
    h = hashlib.sha256()
    with file.open("rb") as stream:
        for chunk in iter(lambda: stream.read(1024 * 1024), b""):
            h.update(chunk)
    return h.hexdigest()

archive = None
for name, (entry, expected) in assets.items():
    path = cache / name
    if path.exists() and digest(path) == expected:
        continue
    if entry and archive is None:
        with urllib.request.urlopen(package_url, timeout=90) as response:
            archive = tarfile.open(fileobj=io.BytesIO(response.read()), mode="r:gz")
    source = archive.extractfile(entry) if entry else urllib.request.urlopen(model_url, timeout=90)
    temp = path.with_suffix(".partial")
    with source, temp.open("wb") as target:
        shutil.copyfileobj(source, target)
    if digest(temp) != expected:
        temp.unlink()
        raise ValueError(f"SHA-256 incorrect: {name}")
    temp.replace(path)
