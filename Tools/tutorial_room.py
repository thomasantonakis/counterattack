"""Bake the reviewed spreadsheet into a player-readable Unity TextAsset."""
import csv
import json
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
SOURCE = ROOT / "Documentation/Plans/Tutorial/RoomActions.csv"
OUTPUT = ROOT / "Assets/Resources/TutorialRoomActions.json"


def compile_row(row, evidence):
    event = int(row["Event ID"])
    kind = row["Input type"]
    step = dict(id=event, kind=kind, team=row["Acting team"], text=row["Coaching text"])
    if not step["text"].strip() or kind not in ("Coaching", "Key", "Hex", "Token"):
        raise ValueError(f"Invalid step {event}")
    if kind == "Coaching":
        if row["Required input"] != "Next" or step["team"]:
            raise ValueError(f"Invalid closing step {event}")
        return step
    if step["team"] not in ("Home", "Away"):
        raise ValueError(f"Missing team at {event}")
    step.update(state=row["Expected state"], outcome=row["Dispatch outcome"])
    check = evidence.pop(event)
    step["seconds"] = int(check["Match seconds"])
    if check["Mover"]:
        step.update(mover=check["Mover"], moveX=int(check["Move X"]), moveZ=int(check["Move Z"]))
    if check["Ball X"]:
        step.update(ballX=int(check["Ball X"]), ballZ=int(check["Ball Z"]))
    if kind == "Key":
        step["key"] = row["Keypress"]
        required = "Press " + step["key"]
        if step["key"] == "R":
            step.update(face=int(row["Resolved face"]), context=row["Dice context"],
                        jackpot=row["Jackpot"] == "True", actor=row["Actor"])
    else:
        step.update(x=int(row["X"]), z=int(row["Z"]))
        required = f'Click hex ({step["x"]}, {step["z"]})'
        if kind == "Token":
            side, shirt, name = row["Token"].split(" ", 2)
            step.update(token=f"{side}:{int(shirt[1:])}", name=name)
            required = "Click " + row["Token"]
    if row["Required input"] != ("Next" if step["team"] == "Away" else required):
        raise ValueError(f"Inconsistent input at {event}")
    return step


if __name__ == "__main__":
    with SOURCE.with_name("RoomEvidence.csv").open(encoding="utf-8", newline="") as stream:
        checks = {int(row["Event ID"]): row for row in csv.DictReader(stream)}
    with SOURCE.open(encoding="utf-8-sig", newline="") as stream:
        steps = [compile_row(row, checks) for row in csv.DictReader(stream)]
    ids = [row["id"] for row in steps]
    if checks or ids != sorted(set(ids)) or len(steps) != 196 or ids[-6:] != [706, 764, 765, 766, 767, 768]:
        raise ValueError("Check the recorded sequence and closing prompts")
    OUTPUT.write_text("[\n" + ",\n".join(json.dumps(s, ensure_ascii=False) for s in steps) + "\n]\n",
                      encoding="utf-8")
