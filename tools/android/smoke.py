"""Smoke test of the Android companion 1.7 on the isolated emulator (ANDROID_SERIAL=emulator-5580), never a real phone.

    python tools/android/smoke.py [path/to/fr.ms3dprint.compagnon-Signed.apk]

Fresh install, launch, and check of the one-form Nextcloud connection screen. No account is contacted. The helpers (tap, type_into, scroll...)
are reused by autonomous_smoke.py. The text typed through adb must be ASCII.
"""
import json, os, re, subprocess, sys, time
from datetime import datetime
import xml.etree.ElementTree as ET

SDK = os.environ.get("ANDROID_HOME") or os.path.join(os.environ.get("LOCALAPPDATA", ""), "Android", "Sdk")
ADB = os.path.join(SDK, "platform-tools", "adb.exe" if os.name == "nt" else "adb")
HERE = os.path.dirname(os.path.abspath(__file__))
PACKAGE = "fr.ms3dprint.compagnon"
DEFAULT_APK = os.path.normpath(os.path.join(HERE, "..", "..", "src", "MS3DPRINT.Manager.Android", "bin", "Release", "net10.0-android", PACKAGE + "-Signed.apk"))
FOLDER = "/sdcard/Documents/Echanges mobile"
env = dict(os.environ, MSYS_NO_PATHCONV="1")


def adb(*args, text=True):
    return subprocess.run([ADB, *args], capture_output=True, text=text, encoding="utf-8" if text else None, errors="replace" if text else None, env=env).stdout


def dump():
    adb("shell", "uiautomator", "dump", "/sdcard/ui.xml")
    xml = adb("exec-out", "cat", "/sdcard/ui.xml")
    return ET.fromstring(xml[xml.find("<?xml"):])


def nodes():
    for n in dump().iter("node"):
        m = re.match(r"\[(\d+),(\d+)\]\[(\d+),(\d+)\]", n.get("bounds", ""))
        if m:
            x1, y1, x2, y2 = map(int, m.groups())
            yield n, (x1 + x2) // 2, (y1 + y2) // 2


def texts():
    return [(n.get("text") or n.get("content-desc") or "").strip() for n, _, _ in nodes() if n.get("text") or n.get("content-desc")]


def tap(label, exact=False, wait=0.8):
    for n, x, y in nodes():
        value = n.get("text") or ""
        description = n.get("content-desc") or ""
        resource = n.get("resource-id") or ""
        hit = label in (value, description, resource) if exact else label.lower() in (value + "|" + description + "|" + resource).lower()
        if hit:
            adb("shell", "input", "tap", str(x), str(y)); time.sleep(wait); return True
    return False


def tap_xy(x, y, wait=0.8): adb("shell", "input", "tap", str(x), str(y)); time.sleep(wait)
def key(code): adb("shell", "input", "keyevent", str(code))


def scroll(down=True, times=1):
    for _ in range(times):
        a, b = (2000, 600) if down else (600, 2000)
        adb("shell", "input", "swipe", "15", str(a), "15", str(b), "400"); time.sleep(0.7)


def type_into(hint, value):
    if not tap(hint): return False
    time.sleep(0.4)
    adb("shell", "input", "keycombination", "KEYCODE_CTRL_LEFT", "KEYCODE_A"); key(67)
    adb("shell", "input", "text", value.replace(" ", "%s")); key(4); time.sleep(0.5)
    return True


results = []


def check(name, ok, detail=""):
    results.append(ok)
    print(("PASS " if ok else "FAIL ") + name + (" — " + detail if detail and not ok else ""))


def require_emulator():
    if env.get("ANDROID_SERIAL") != "emulator-5580" or adb("shell", "getprop", "ro.kernel.qemu").strip() != "1":
        sys.exit("Utilisez l’émulateur isolé emulator-5580 (ANDROID_SERIAL), jamais un téléphone réel.")


def main():
    apk = sys.argv[1] if len(sys.argv) > 1 else DEFAULT_APK
    if not os.path.exists(apk):
        sys.exit("APK introuvable : " + apk)
    require_emulator()
    adb("uninstall", PACKAGE)
    check("installation", "Success" in adb("install", "-r", apk))
    adb("shell", "am", "start", "-n", PACKAGE + "/crc64e3f0437053d7f200.MainActivity")
    time.sleep(9)
    check("démarrage", bool(adb("shell", "pidof", PACKAGE).strip()))
    seen = "\n".join(texts()) + "\n" + "\n".join(n.get("resource-id", "") for n, _, _ in nodes())
    check("écran de connexion : cloud prérempli", "cloud.ms3dprint.fr" in seen and "WorkshopSignInServer" in seen, seen[:200])
    check("identifiant, mot de passe, Se connecter", all(r in seen for r in ("WorkshopSignInUser", "WorkshopSignInPassword", "WorkshopSignIn")))
    check("autre adresse et navigateur", "WorkshopOtherAddress" in seen and "WorkshopUseBrowser" in seen)
    print(f"\n{sum(results)}/{len(results)} vérifications réussies")
    sys.exit(0 if all(results) else 1)


if __name__ == "__main__":
    main()