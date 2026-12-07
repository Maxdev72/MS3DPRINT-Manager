"""Exercise printer observations on the isolated Android reference emulator.

Run after building the release APK. ANDROID_SERIAL must select the reference emulator.
By default this also runs the existing fresh-install smoke flow; --monitoring-only
reuses its already configured fictitious exchange folder. Never runs on a real phone.
"""
import copy
import json
import pathlib
import sys
import tempfile
import time
from datetime import datetime, timedelta

import smoke


def visible():
    return "\n".join(smoke.texts())


def choose_exchange_folder(name):
    assert smoke.tap("Onglet Plus", exact=True)
    assert smoke.tap("Réglages et dossier Nextcloud", exact=True)
    assert smoke.tap("Changer de dossier", wait=2)
    # This picker exposes breadcrumb navigation when reopening the saved folder.
    if not smoke.tap("Documents", exact=True, wait=1):
        assert smoke.tap("Show roots", wait=1) or smoke.tap("Afficher les racines", wait=1)
        for root in ("sdk_gphone", "Stockage interne", "Internal storage"):
            if smoke.tap(root, wait=1):
                break
        assert smoke.tap("Documents", exact=True, wait=1)
    assert smoke.tap(name, exact=True, wait=1)
    assert smoke.tap("USE THIS FOLDER", exact=True, wait=1) or smoke.tap("Utiliser ce dossier", exact=True, wait=1)
    assert smoke.tap("ALLOW", exact=True, wait=2) or smoke.tap("AUTORISER", exact=True, wait=2)


def check_folders():
    smoke.adb("shell", "mkdir -p '/sdcard/Documents/Monitoring smoke B'")
    choose_exchange_folder("Monitoring smoke B")
    assert smoke.tap("Onglet Plus", exact=True)
    assert smoke.tap("Surveillance des imprimantes", exact=True)
    text = visible()
    smoke.check("surveillance : autre dossier vide ne montre pas les anciennes machines", "Aucune publication reçue" in text and "A1 de test" not in text, text)
    choose_exchange_folder("Echanges mobile")
    assert smoke.tap("Onglet Plus", exact=True)
    assert smoke.tap("Surveillance des imprimantes", exact=True)
    smoke.check("surveillance : retour au premier atelier retrouve ses observations", "A1 de test" in visible())


def main():
    if smoke.adb("shell", "getprop", "ro.kernel.qemu").strip() != "1":
        raise RuntimeError("Use an isolated emulator, never a real phone")
    if smoke.env.get("ANDROID_SERIAL") != "emulator-5580":
        raise RuntimeError("Select the isolated reference emulator with ANDROID_SERIAL=emulator-5580")
    if "--monitoring-only" not in sys.argv:
        try:
            smoke.main()
        except SystemExit as result:
            if result.code:
                raise
    original = smoke.adb("exec-out", "cat", smoke.FOLDER + "/etat-pc.json")
    sample = json.loads(original)
    now = datetime.now().astimezone()
    sample["GeneratedAt"] = now.isoformat()
    sample["MonitoringVersion"] = 1
    sample["MonitoringProblem"] = None
    sample["Printers"] = [{
        "Id": "11111111-2222-3333-4444-555555555555", "Name": "A1 de test", "Model": "A1",
        "ConnectionState": "Online", "ObservedAt": now.isoformat(),
        "Status": {"State": "RUNNING", "Percent": 42, "RemainingMinutes": 18,
                   "Layer": 12, "TotalLayers": 100, "JobName": "Piece fictive",
                   "Nozzle": 210, "NozzleTarget": 210, "Bed": 60, "BedTarget": 60,
                   "Chamber": None, "Alerts": [], "Trays": []},
        "Alerts": [{"Code": "HMS_TEST", "Severity": "Grave", "Message": "Verifier le filament fictif"}]
    }]
    with tempfile.TemporaryDirectory(prefix="ms3d-monitoring-smoke-") as temporary:
        path = pathlib.Path(temporary) / "etat-pc.json"

        def publish(data):
            path.write_text(json.dumps(data, ensure_ascii=False), encoding="utf-8")
            smoke.adb("push", str(path), smoke.FOLDER + "/etat-pc.json")
            assert smoke.tap("Actualiser l’atelier", exact=True, wait=2), "Refresh header missing"

        try:
            publish(sample)
            if "--folders-only" in sys.argv:
                check_folders()
                print(f"\n{sum(smoke.results)}/{len(smoke.results)} verifications reussies", flush=True)
                return 0 if all(smoke.results) else 1
            assert smoke.tap("Onglet Plus", exact=True)
            assert smoke.tap("Surveillance des imprimantes", exact=True, wait=2)
            text = visible()
            smoke.check("surveillance : progression et couches", "42 %" in text and "12 / 100" in text, text)
            smoke.scroll(True, 2)
            text = visible()
            smoke.check("surveillance : temperatures et alerte", "210" in text and "HMS_TEST" in text, text)
            smoke.scroll(False, 3)

            stale = copy.deepcopy(sample)
            stale["Printers"][0]["ObservedAt"] = (now - timedelta(minutes=11)).isoformat()
            publish(stale)
            smoke.check("surveillance : vraie anciennete de l observation", "Données anciennes" in visible())

            offline = copy.deepcopy(stale)
            offline["Printers"][0]["ConnectionState"] = "Offline"
            publish(offline)
            text = visible()
            smoke.check("surveillance : hors ligne conserve le dernier etat date", "Hors ligne" in text and "42 %" in text and "Données anciennes" in text, text)

            backup = smoke.FOLDER + "/etat-pc-monitoring-backup.tmp"
            smoke.adb("shell", f"mv '{smoke.FOLDER}/etat-pc.json' '{backup}'")
            assert smoke.tap("Actualiser l’atelier", exact=True, wait=2)
            text = visible()
            smoke.check("surveillance : fichier absent conserve la copie", "Hors ligne" in text and "pas encore publié" in text, text)
            smoke.adb("shell", f"mv '{backup}' '{smoke.FOLDER}/etat-pc.json'")

            damaged = copy.deepcopy(sample)
            damaged["Printers"] = [None]
            publish(damaged)
            text = visible()
            smoke.check("surveillance : donnees incompletes sans crash ni perte du cache", "Hors ligne" in text and "incomplètes" in text, text)

            legacy = copy.deepcopy(sample)
            legacy.pop("MonitoringVersion")
            legacy.pop("Printers")
            publish(legacy)
            smoke.check("surveillance : ancien PC explique", "Mettez Manager à jour sur le PC" in visible())

            failed = copy.deepcopy(sample)
            failed["Printers"] = None
            failed["MonitoringProblem"] = "ReadError"
            publish(failed)
            smoke.check("surveillance : capture PC indisponible expliquee", "surveillance du PC est indisponible" in visible())

            publish(sample)
            smoke.key(3)  # Home: stop the visible-page refresh timer.
            time.sleep(1)
            resumed = copy.deepcopy(sample)
            resumed["Printers"][0]["Status"]["Percent"] = 43
            path.write_text(json.dumps(resumed), encoding="utf-8")
            smoke.adb("push", str(path), smoke.FOLDER + "/etat-pc.json")
            smoke.adb("shell", "am", "start", "-n", smoke.PACKAGE + "/crc64e3f0437053d7f200.MainActivity")
            time.sleep(3)
            smoke.check("surveillance : retour premier plan relit les observations", "43 %" in visible())
            screenshot = pathlib.Path(__file__).resolve().parents[2] / "outputs/android-monitoring/monitoring.png"
            screenshot.parent.mkdir(parents=True, exist_ok=True)
            screenshot.write_bytes(smoke.adb("exec-out", "screencap", "-p", text=False))
            smoke.key(4)
            time.sleep(1)
            smoke.check("surveillance : retour revient a Saisir", "Saisir" in smoke.texts()[:3])
            assert smoke.tap("Onglet Atelier", exact=True)
            smoke.scroll(False, 4)
            smoke.check("surveillance : accessible depuis Atelier", smoke.tap("Surveillance des imprimantes", exact=True) and "Mes imprimantes" in visible())
            if "--folders" in sys.argv:
                check_folders()
        finally:
            path.write_text(original, encoding="utf-8")
            smoke.adb("push", str(path), smoke.FOLDER + "/etat-pc.json")
    print(f"\n{sum(smoke.results)}/{len(smoke.results)} verifications reussies", flush=True)
    return 0 if all(smoke.results) else 1


if __name__ == "__main__":
    sys.exit(main())
