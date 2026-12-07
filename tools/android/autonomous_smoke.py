"""Connection-form validation of Compagnon 1.7 on the isolated emulator.

Uses only fictitious credentials and an HTTP address that is refused before any network request.
It does not contact a real Nextcloud account. The tabs (Projets, Taches, Clients, Documents) need a signed-in workshop
and are not reachable here. Run after building the APK.
"""
import pathlib
import sys
import time

import smoke


def visible():
    return "\n".join(smoke.texts())


def main():
    smoke.require_emulator()
    if "--direct-only" not in sys.argv:
        try:
            smoke.main()
        except SystemExit as result:
            if result.code:
                raise
    smoke.check("lien Autre adresse", smoke.tap("WorkshopOtherAddress", exact=True))
    smoke.check("formulaire rempli", smoke.type_into("WorkshopSignInServer", "http://example.invalid/")
                and smoke.type_into("WorkshopSignInUser", "demo") and smoke.type_into("WorkshopSignInPassword", "fictitious-password"))
    assert smoke.tap("WorkshopSignIn", exact=True, wait=3)
    smoke.check("HTTP refuse sans connexion reseau", "Indiquez l’adresse HTTPS" in visible())
    smoke.check("aucun acces memorise", "Non connecté" in visible())
    picture = pathlib.Path(__file__).resolve().parents[2] / "outputs/autonomous/connection-screen.png"
    picture.parent.mkdir(parents=True, exist_ok=True)
    picture.write_bytes(smoke.adb("exec-out", "screencap", "-p", text=False))
    smoke.key(4); time.sleep(1.5)
    smoke.check("retour quitte l’application depuis la connexion", "Connexion à votre Nextcloud" not in visible())
    print(f"\n{sum(smoke.results)}/{len(smoke.results)} verifications reussies", flush=True)
    return 0 if all(smoke.results) else 1


if __name__ == "__main__":
    sys.exit(main())
