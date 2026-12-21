"""Stage the sculpt, Cycles bakes, atlas, FBX and portrait for each selected tier."""
import argparse
import os
from pathlib import Path
import subprocess
import sys


def build(blender, output, tier):
    src = Path(__file__).resolve().parent
    stage = output.resolve() / str(tier)
    stage.mkdir(parents=True, exist_ok=True)
    # Original art patterns run from the red crown to the amber lamp.
    # Keep the staging directory in shop order, with Skiff in slot 1.
    pattern = (None, 1, 8, 7, 6, 5, 4, 3, 2)[tier]
    env = dict(os.environ, SKIFF_OUT=str(stage), REGALIA_PATTERN=str(pattern))
    env.pop("SKIFF_FINISH", None)
    model = [blender, "-b", "--factory-startup", "--python-exit-code", "2",
             "-P", str(src / "skiff.py")]
    subprocess.run(model, env=env, check=True)
    subprocess.run([sys.executable, str(src / "skiff_finish.py")], env=env, check=True)
    env["SKIFF_FINISH"] = "1"
    subprocess.run(model, env=env, check=True)


if __name__ == "__main__":
    cli = argparse.ArgumentParser(description=__doc__)
    cli.add_argument("--blender", default="blender")
    cli.add_argument("--output", type=Path, required=True)
    cli.add_argument("--tiers", type=int, nargs="+", choices=range(1, 9), default=range(2, 9))
    options = cli.parse_args()
    for selected in options.tiers:
        build(options.blender, options.output, selected)
