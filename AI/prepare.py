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

# Standalone browser builds for the optional ONNX classifier.
for filename, url, expected in [
    ("ort.wasm.min.mjs", "https://cdn.jsdelivr.net/npm/onnxruntime-web@1.20.1/dist/ort.wasm.min.mjs", "f53ed4792e758e7232f779d479eb8931b97ff3ab2e3b9a33ee00d1251ffdaad6"),
    ("ort-wasm-simd-threaded.mjs", "https://cdn.jsdelivr.net/npm/onnxruntime-web@1.20.1/dist/ort-wasm-simd-threaded.mjs", "745eb7c0ce6f18a6aa521971b2877babc7ffb27eecb58ab3bc6e5ef4692672e8"),
    ("ort-wasm-simd-threaded.wasm", "https://cdn.jsdelivr.net/npm/onnxruntime-web@1.20.1/dist/ort-wasm-simd-threaded.wasm", "207d02be4591c156b0a98f024f3d58005b5b04c92274d759fb390338c63559ea"),
    ("tokenizers.min.mjs", "https://cdn.jsdelivr.net/npm/@huggingface/tokenizers@0.2.0/dist/tokenizers.min.mjs", "258e46332101335ce8d95aed7745b19ac3b46d37f3e159a89cf894c2ea9b1d3a"),
    ("tokenizers-LICENSE", "https://cdn.jsdelivr.net/npm/@huggingface/tokenizers@0.2.0/LICENSE", "c71d239df91726fc519c6eb72d318ec65820627232b2f796219e87dcf35d0ab4"),
]:
    path = cache / filename
    if path.exists() and digest(path) == expected:
        continue
    temp = path.with_suffix(".partial")
    with urllib.request.urlopen(url, timeout=90) as response, temp.open("wb") as target:
        shutil.copyfileobj(response, target)
    if digest(temp) != expected:
        temp.unlink()
        raise ValueError(f"SHA-256 incorrect: {filename}")
    temp.replace(path)
