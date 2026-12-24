#!/usr/bin/env python3
"""Build and run a local-only Memento test world with all gameplay features on."""
import fcntl
import os
from pathlib import Path
import shutil
import socket
import subprocess
import sys

WORLD = Path(__file__).resolve().parent
RUN = WORLD / ".dev-all-features"
PATCH = "Data/Files/FrostAndEmber-HQ41-Stillheart"
PORT = 2600


def main():
    os.umask(0o077)
    if len(sys.argv) != 1:
        sys.exit("Usage: ./build-and-run-all-features-dev.py")
    for tool in ("mono", "mcs"):
        if not shutil.which(tool):
            sys.exit(f"Missing {tool}. Install the Mono SDK first.")
    for path in ("roslyn/csc.exe", "Microsoft.CodeDom.Providers.DotNetCompilerPlatform.dll"):
        if not (WORLD / path).is_file():
            sys.exit(f"Missing {WORLD / path}. Restore the Memento runtime compiler first.")
    subprocess.run([sys.executable, WORLD / "Source/Tools/verify-fe-patch.py", WORLD / PATCH],
                   check=True)

    # Keep the lock across exec, including the interval before Mono starts listening.
    for name in ("", "Data", "Saves", "Backups", "Logs", "Info", "Info/Scripts"):
        path = RUN / name
        if path.is_symlink():
            sys.exit(f"Refusing a shared runtime directory: {path}")
        path.mkdir(exist_ok=True)
    lock = (RUN / ".lock").open("a")
    try:
        fcntl.flock(lock, fcntl.LOCK_EX | fcntl.LOCK_NB)
    except BlockingIOError:
        sys.exit(f"Already running: {RUN}")
    os.set_inheritable(lock.fileno(), True)
    with socket.socket() as probe:
        try:
            probe.bind(("127.0.0.1", PORT))
        except OSError as exc:
            sys.exit(f"Cannot use 127.0.0.1:{PORT}: {exc}")

    # Only the sources, compiler and map assets are shared. The script cache,
    # writable server data and saves belong to this instance.
    for name in ("Source", "roslyn", "Microsoft.CodeDom.Providers.DotNetCompilerPlatform.dll",
                 "Data/Files", "Data/Bounds.bin"):
        link = RUN / name
        if not link.is_symlink():
            link.symlink_to(WORLD / name)
        elif link.resolve() != (WORLD / name).resolve():
            sys.exit(f"Unexpected development link: {link}")
    for name in ("Decoration", "InscriptionRecipeDrop", "Localization", "Lornmere",
                 "RateConfig", "RichVeins", "Spawns", "System"):
        target = RUN / "Data" / name
        if target.is_symlink():
            sys.exit(f"Refusing a shared config directory: {target}")
        shutil.copytree(WORLD / "Data" / name, target, dirs_exist_ok=True)
    shutil.copytree(WORLD / "Info", RUN / "Info", dirs_exist_ok=True,
                    ignore=shutil.ignore_patterns("bin", "obj"))
    shutil.copy2(WORLD / "Source/Tools/AllFeaturesDev.cs", RUN / "Info/Scripts")

    system = WORLD / "Source/System"
    sources = sorted(p for p in system.rglob("*.cs") if "obj" not in p.parts)
    print(f"Building Memento in {RUN}", flush=True)
    subprocess.run(["mcs", "-optimize+", "-unsafe", "-t:exe", "-out:WorldLinux.exe",
                    f"-win32icon:{system / 'icon.ico'}", "-nowarn:219,414",
                    "-d:NEWTIMERS", "-d:NEWPARENT", "-d:MONO", "-main:Server.Core",
                    *sources], cwd=RUN, check=True)

    os.chdir(RUN)
    env = {k: v for k, v in os.environ.items() if not k.startswith("UO_")}
    env.update(UO_FE_QUEST_ENABLED="1", UO_FE_MAP_PATCH_DIRECTORY=PATCH,
               UO_RIFT_EXPEDITION="on", UO_BRITAIN_NAVAL_SIEGE="on", UO_NAVAL_COMBAT="on",
               UO_DEV_LOCAL_PORT=str(PORT))
    print(f"Starting all features on 127.0.0.1:{PORT} | Saves: {RUN / 'Saves'}", flush=True)
    if not (RUN / "Saves/Accounts/accounts.xml").exists():
        print("First launch: set a test-only password for DevOwner when prompted.", flush=True)
    os.execvpe("mono", ["mono", "./WorldLinux.exe"], env)


if __name__ == "__main__":
    try:
        main()
    except subprocess.CalledProcessError as error:
        sys.exit(error.returncode)
