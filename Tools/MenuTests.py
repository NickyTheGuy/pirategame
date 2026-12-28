"""Run the Mac player's menu and audio checks without taking desktop focus."""

import concurrent.futures
import os
from pathlib import Path
import struct
import subprocess
import sys
import tempfile


def check(root, app, case, switches, expected, size=(1280, 720)):
    folder = root / case
    folder.mkdir()
    (folder / "tmp").mkdir()
    # The Mac player writes Builds/ beside its bundle regardless of cwd.
    # APFS clones keep independent captures without copying the asset data.
    player = folder / app.name
    subprocess.run(["/bin/cp", "-cR", app, player], check=True)
    env = dict(os.environ, TMPDIR=str(folder / "tmp") + "/",
               PIRATE_TEST_RUN=f"{root.name}.{case}.")

    def play(name, flags, success):
        log = folder / f"{name}.log"
        command = [player / "Contents/MacOS/Pirate Game", "-batchmode", "-mute",
                   "-screen-width", str(size[0]), "-screen-height", str(size[1]),
                   "-logFile", log, *flags]
        with (folder / f"{name}-console.log").open("wb") as console:
            subprocess.run(command, cwd=folder, env=env, stdout=console,
                           stderr=subprocess.STDOUT, timeout=150, check=True)
        lines = log.read_text(errors="replace").splitlines()
        if success not in lines or any("Exception:" in line or "ReadPixels was" in line for line in lines):
            raise RuntimeError(f"Check {log}")

    play("player", switches, expected)
    if "-settingsTest" in switches:
        # Reading saved preferences depends on this specific player exiting.
        play("reload", [*switches, "-settingsReload"], "Settings reload passed")
        for name in ("Settings", "Game", "Pause", "PauseSettings", "Drag"):
            image = folder / "Builds" / f"{name}.png"
            with image.open("rb") as png:
                dimensions = struct.unpack(">II", png.read(24)[16:])
            if dimensions != size or image.stat().st_size < 10000:
                raise RuntimeError(f"Unexpected capture at {image}")


def main():
    if sys.platform != "darwin":
        sys.exit("This runner uses the macOS player and APFS clones.")
    base = Path.home() / "ChatGPT" / "Pirate Game"
    app = base / "Pirate Game.app"
    if not (app / "Contents/MacOS/Pirate Game").is_file():
        sys.exit("Build the Mac player with Tools/Mac.command build first.")
    root = Path(tempfile.mkdtemp(prefix="menu-tests.", dir=base))
    print(f"Test output in {root}", flush=True)
    cases = [
        ("panel", ["-solo", "-windTest", "-windHudTest"], "Developer panel test passed"),
        ("settings", ["-settingsTest"], "Settings test passed"),
        ("compact", ["-settingsTest"], "Settings test passed", (900, 540)),
        ("scenes", ["-solo", "-sceneMenuTest"], "Scene menu test passed"),
        ("audio", ["-solo", "-deckAudioTest", "-deckSounds"], "Deck audio passed"),
    ]
    failed = False
    with concurrent.futures.ThreadPoolExecutor(max_workers=3) as pool:
        tasks = {pool.submit(check, root, app, *case): case[0] for case in cases}
        for task in concurrent.futures.as_completed(tasks):
            if task.exception():
                failed = True
                print(f"FAIL {tasks[task]} — {task.exception()}", flush=True)
            else:
                print(f"PASS {tasks[task]}", flush=True)
    return int(failed)


if __name__ == "__main__":
    sys.exit(main())
