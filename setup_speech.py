"""Install optional local caption voices. This is never run by the game."""

import argparse
from hashlib import sha256
import os
from pathlib import Path
import shutil
import subprocess
import sys
import tempfile

from spoken_lines import HOME, MODEL, STYLES, Voices


BASE = "https://github.com/thewh1teagle/kokoro-onnx/releases/download/model-files-v1.0/"
EXPECTED = {
    MODEL: "6e742170d309016e5891a994e1ce1559c702a2ccd0075e67ef7157974f6406cb",
    STYLES: "bca610b8308e8d99f32e6fe4197e7ec01679264efed0cac9140fe9c29f1fbf7d",
}
PACKAGES = ("kokoro-onnx==0.5.0", "onnxruntime==1.32.0", "espeakng-loader==0.2.4")


def verified(file, expected):
    if not file.is_file():
        return False
    digest = sha256()
    with file.open("rb") as stream:
        for block in iter(lambda: stream.read(1 << 20), b""):
            digest.update(block)
    return digest.hexdigest() == expected


def install(cache=None):
    os.umask(0o077)
    HOME.mkdir(parents=True,exist_ok=True)
    for name,expected in EXPECTED.items():
        target = HOME/name
        if verified(target,expected):
            continue
        if target.exists():
            raise SystemExit(f"Unexpected file at {target}. Preserved it and stopped.")
        with tempfile.TemporaryDirectory(dir=HOME) as tmp:
            stage=Path(tmp)/name
            if cache:
                shutil.copyfile(cache/name,stage)
            else:
                subprocess.run(["curl","--fail","--location","--proto","=https","--retry","2",
                                "--max-time","300","--output",str(stage),BASE+name],check=True)
            if not verified(stage,expected):
                raise SystemExit(f"Failed to verify {name}")
            stage.replace(target)
    exe=HOME/"runtime/bin/python"
    if not exe.is_file():
        subprocess.run(["uv","venv","--python",sys.executable,str(HOME/"runtime")],check=True)
    subprocess.run(["uv","pip","install","--python",str(exe),*PACKAGES],check=True)
    voices=Voices()
    try:
        audio=voices.line(dict(text="Hello.",person=0,male=False,classic=False,mood="happy"))
        if not audio.startswith(b"RIFF"):
            raise SystemExit("Voice validation failed")
    finally:
        voices.close()
    print("Local student voices ready. Choose a playback mode in the sound mixer.")


if __name__=="__main__":
    parser=argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--from-cache",type=Path)
    install(parser.parse_args().from_cache)

