"""Direct-workshop navigation and connection validation on the isolated emulator.

Uses only fictitious credentials and rejects HTTP before any network request.
It does not configure or contact a real Nextcloud account. Run after building the APK.
"""
import pathlib
import sys
import time

import smoke


def visible():
    return "\n".join(smoke.texts())


def find_and_tap(label):
    for _ in range(7):
        if smoke.tap(label, exact=True):
            return True
        smoke.scroll(True)
    return False


def fill(label, text):
    for _ in range(7):
        if smoke.type_into(label, text):
            return True
        smoke.scroll(True)
    return False


def main():
    if smoke.env.get("ANDROID_SERIAL") != "emulator-5580" or smoke.adb("shell", "getprop", "ro.kernel.qemu").strip() != "1":
        raise RuntimeError("Use the isolated reference emulator, never a real phone")
    if "--direct-only" not in sys.argv:
        try:
            smoke.main()
        except SystemExit as result:
            if result.code:
                raise
    assert smoke.tap("Onglet Plus", exact=True)
    smoke.check("atelier autonome accessible", smoke.tap("Mon atelier autonome", exact=True) and "Connectez Nextcloud" in visible())
    smoke.check("connexion directe accessible depuis atelier", smoke.tap("Connexion directe Nextcloud", exact=True) and "WebDAV" in visible())
    smoke.check("adresse et compte accessibles", fill("WorkshopDavUrl", "http://example.invalid/Atelier/") and fill("WorkshopDavUser", "demo"))
    assert fill("WorkshopDavPassword", "fictitious-password")
    assert find_and_tap("Connecter mon atelier")
    smoke.scroll(False, 6)
    smoke.check("HTTP refuse sans connexion reseau", "Indiquez l’adresse HTTPS" in visible())
    smoke.key(4); time.sleep(1)
    smoke.check("brouillon connexion protege avant sortie", "Quitter la connexion" in visible())
    assert smoke.tap("Annuler", exact=True)
    smoke.check("annuler conserve le formulaire", "WebDAV" in visible() and "Quitter la connexion" not in visible())
    smoke.key(4); time.sleep(1)
    assert smoke.tap("Confirmer", exact=True)
    smoke.check("abandon confirme revient au menu", "Mon atelier autonome" in visible())
    assert smoke.tap("Connexion directe Nextcloud", exact=True)
    smoke.scroll(False, 3)
    fields = [n for n, _, _ in smoke.nodes() if n.get("resource-id", "").endswith("WorkshopDavUrl")]
    smoke.check("aucun acces invalide memorise", bool(fields) and "http://example.invalid" not in fields[0].get("text", ""))
    picture = pathlib.Path(__file__).resolve().parents[2] / "outputs/autonomous/connection-screen.png"
    picture.parent.mkdir(parents=True, exist_ok=True)
    picture.write_bytes(smoke.adb("exec-out", "screencap", "-p", text=False))
    smoke.key(4); time.sleep(1)
    assert smoke.tap("Onglet Plus", exact=True)
    smoke.check("copie PC conservee", find_and_tap("Calendrier et demandes (copie PC)") and "Consulter" in visible())
    print(f"\n{sum(smoke.results)}/{len(smoke.results)} verifications reussies", flush=True)
    return 0 if all(smoke.results) else 1


if __name__ == "__main__":
    sys.exit(main())
