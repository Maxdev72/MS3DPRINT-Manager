"""Android task edit integration test. Runs only against the isolated reference emulator.

Build tools/MobileTaskBridgeSmoke and the Android APK first; select the emulator with ANDROID_SERIAL.
The host worker refuses real workspaces. All task data stays in a newly created temporary workspace.
"""
import json
import os
import pathlib
import subprocess
import tempfile
import time
import sys
import smoke

REPO = pathlib.Path(__file__).resolve().parents[2]
WORKER = REPO / "tools/MobileTaskBridgeSmoke/bin/Release/net10.0/MobileTaskBridgeSmoke.dll"


def worker(action, root):
    result = subprocess.run(["dotnet", str(WORKER), action, str(root)], capture_output=True, text=True, encoding="utf-8", check=True)
    return json.loads(result.stdout)


def refresh():
    if not smoke.tap("Actualiser l’atelier", exact=True, wait=2):
        raise AssertionError("Bouton Actualiser introuvable")


def transfer(root, expected_commands):
    folder = root / "Echanges mobile"
    workspace_id = json.loads((folder / "etat-pc.json").read_text(encoding="utf-8-sig"))["WorkspaceId"]
    for attempt in range(20):
        names = smoke.adb("shell", f"ls '{smoke.FOLDER}'").splitlines()
        commands = {}
        for name in names:
            if name.startswith("modification-tache-") and name.endswith(".json"):
                content = smoke.adb("exec-out", "cat", smoke.FOLDER + "/" + name)
                if json.loads(content).get("WorkspaceId") == workspace_id:
                    commands[name] = content
        if len(commands) >= expected_commands:
            break
        time.sleep(0.25)
    else:
        raise AssertionError("La modification n’est pas arrivée dans le dossier d’échange")
    for name, content in commands.items():
        (folder / name).write_text(content, encoding="utf-8")
    result = worker("process", root)
    for receipt in folder.glob("resultat-tache-*.json"):
        smoke.adb("push", str(receipt), smoke.FOLDER + "/" + receipt.name)
    smoke.adb("push", result["Snapshot"], smoke.FOLDER + "/etat-pc.json")
    refresh()
    return result


def save_title(title):
    assert smoke.type_into("MobileTaskTitle", title), "Champ titre introuvable"
    # Check what the emulator's keyboard actually entered before saving an intention.
    assert any(n.get("resource-id", "").endswith("MobileTaskTitle") and n.get("text") == title
               for n, _, _ in smoke.nodes()), "Le clavier a modifié le titre saisi"
    assert smoke.tap("Enregistrer sur le téléphone", exact=True, wait=3), "Enregistrement introuvable"


def main():
    if not WORKER.exists():
        raise RuntimeError("Compiler tools/MobileTaskBridgeSmoke avant ce test")
    if smoke.adb("shell", "getprop", "ro.kernel.qemu").strip() != "1":
        raise RuntimeError("Ce test exige un émulateur isolé, jamais un téléphone réel")
    if "--tasks-only" not in sys.argv:
        try:
            smoke.main()
        except SystemExit as result:
            if result.code:
                raise
    smoke.adb("shell", "am", "force-stop", smoke.PACKAGE)
    smoke.adb("shell", "am", "start", "-n", smoke.PACKAGE + "/crc64e3f0437053d7f200.MainActivity")
    time.sleep(4)

    root = pathlib.Path(tempfile.mkdtemp(prefix="ms3d-android-task-smoke-"))
    initial = worker("init", root)
    print("Atelier fictif :", root, flush=True)
    smoke.adb("push", initial["Snapshot"], smoke.FOLDER + "/etat-pc.json")
    refresh()
    assert smoke.tap("Onglet Atelier", exact=True)
    assert smoke.tap("Modifier la tâche", exact=True)
    save_title("Mobile title")
    result = transfer(root, 1)
    smoke.check("modification appliquee sur le PC", result["Tasks"][0]["Title"] == "Mobile title")
    smoke.check("recu applique visible sur le telephone", any("Appliquée sur le PC" in text for text in smoke.texts()))

    worker("pc-edit", root)  # Keep the older snapshot on the phone to exercise a genuine conflict.
    assert smoke.tap("Modifier la tâche", exact=True)
    save_title("Proposition en conflit")
    result = transfer(root, 2)
    smoke.check("conflit sans ecrasement", result["Tasks"][0]["Title"] == "Mobile title" and result["Tasks"][0]["Notes"] == "Note PC concurrente")
    smoke.check("proposition conservee sur le telephone", any("Conflit" in text for text in smoke.texts()) and any("Proposition en conflit" in text for text in smoke.texts()))

    assert smoke.tap("Nouvelle tâche", exact=True)
    save_title("Creation mobile")
    result = transfer(root, 3)
    smoke.check("creation appliquee une seule fois", len(result["Tasks"]) == 2 and any(task["Title"] == "Creation mobile" for task in result["Tasks"]))
    smoke.check("anciens transferts sans double application", sum(task["Title"] == "Mobile title" for task in result["Tasks"]) == 1)
    print(f"\n{sum(smoke.results)}/{len(smoke.results)} verifications reussies", flush=True)
    print("Atelier fictif conserve pour inspection :", root, flush=True)
    raise SystemExit(0 if all(smoke.results) else 1)


if __name__ == "__main__":
    main()
