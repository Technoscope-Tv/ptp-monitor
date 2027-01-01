# Technoscope PTP Monitor · Handbuch {#baslangic}

Windows 10 / 11 · by Kamil Özgen · Technoscope

![Hauptfenster](../ekran/ptp-de-acik.png)

## Wofür? {#ne}

Das Programm hört die **PTP-Uhren (IEEE 1588)** im Netz mit: welches Gerät Grandmaster ist, wie viele Master es gibt, welche Domain und welches Profil genutzt werden und ob die Nachrichten regelmäßig ankommen. Gemacht für die schnelle Fehlersuche in SMPTE-ST-2110-, AES67- und Dante-Netzen.

Das Programm **hört nur mit**. Ohne Master-Modus wird nichts ins Netz gesendet. Keine Installation nötig.

> Ein Diagnosewerkzeug, kein Messgerät. Wegen Windows-Software-Zeitstempeln ist keine Offset-Messung im Nanosekundenbereich möglich. Die Spalten „Ca. Abw.“ und „Jitter“ geben einen Anhaltspunkt im Millisekundenbereich.

## Schnellstart {#hizli}

1. Zip herunterladen und entpacken, exe doppelklicken. Administratorrechte mit **Ja** bestätigen (Firewall-Regel für UDP 319/320).
2. Unter **Netzwerkkarte** die Karte im PTP-Netz wählen.
3. Läuft auf diesem PC Dante Controller oder Dante Virtual Soundcard, **„Dante Controller … läuft“** ankreuzen.
4. **Mithören starten** klicken. Grandmaster und Geräte erscheinen nach wenigen Sekunden.

> Meldet Windows „unbekannter Herausgeber“: **Weitere Informationen → Trotzdem ausführen**.

## Netzwerkkarte {#kart}

- Alle Kabel- und WLAN-Karten werden mit IP-Adressen angezeigt. VLANs, die in Windows als eigene virtuelle Adapter erscheinen, sind ebenfalls wählbar.
- Auf der gewählten Karte tritt das Programm 224.0.1.129 (PTP), 224.0.1.130–132 (PTPv1-Subdomains) und 224.0.0.107 (Peer-to-Peer) bei.
- Unter der Karte stehen IP, Maske und MAC-Adresse.

## Dante und geteilte Ports {#dante}

PTP nutzt die UDP-Ports 319 und 320. Dante Controller und Dante Virtual Soundcard öffnen diese Ports ebenfalls.

- **Kästchen angekreuzt:** Ports werden geteilt geöffnet; das Programm läuft neben der Dante-Software.
- **Kästchen nicht angekreuzt:** Ports werden exklusiv geöffnet. Belegt ein anderes Programm sie, nennt das Programm dessen Namen und empfiehlt das Kästchen.
- Lassen sich die Ports auch geteilt nicht öffnen, belegt ein anderes Programm sie exklusiv; dieses Programm schließen.

## Übersicht und Tabelle {#tablo}

Die **Übersicht** zeigt je Domain den besten Master laut BMCA: wahrscheinliches Profil, Grandmaster-ID und Hersteller, Priority 1/2, Clock Class, Genauigkeit, Zeitquelle, Sync- und Announce-Rate, One-/Two-Step und Anzahl der Clients.

**Tabellenspalten:**

| Spalte | Bedeutung |
|---|---|
| Rolle | Master (sendet Announce), Client (sendet Delay_Req / Pdelay), Dieser PC (Master-Modus) |
| Domain | PTPv2-Domain oder PTPv1-Subdomain (z. B. `_DFLT`) |
| Clock ID / Hersteller | Uhrenkennung; Hersteller, wenn aus einer MAC-Adresse abgeleitet |
| P1/P2, Class, Genauigkeit | Grandmaster-Daten aus der Announce-Nachricht |
| Sync/s, Ann./s | Nachrichten pro Sekunde (bei Clients Delay_Req-Rate) |
| Ca. Abw. | Ungefähre Differenz zwischen PTP-Zeit und Uhr dieses Computers. `1970`: Grandmaster nicht auf Echtzeit gestellt |
| Jitter | Streuung der Sync-Ankunftsabstände |

- **Grüne Zeile:** bester Master der Domain.
- **Rote Zeile:** konkurrierender oder stummer Master.
- **Nach Excel** speichert die Tabelle als farbige `.xlsx`; **Liste leeren** setzt die Zähler zurück.

Das wahrscheinliche Profil ergibt sich aus Domain und Nachrichtenintervallen: Domain 127 + 4 Announce/s → SMPTE ST 2059-2; Domain 0 + 8 Sync/s → AES67 / Dante PTPv2; PTPv1 → Dante-Standard.

## Warnungen {#uyarilar}

- **Mehrere Grandmaster:** In derselben Domain melden sich verschiedene Grandmaster. Normalerweise wird der Verlierer passiv; sonst ist eine Domain-/Profileinstellung falsch.
- **Keine Announce-Nachrichten:** seit 3 Announce-Intervallen nichts empfangen (Kabel, Switch, IGMP oder GM-Ausfall).
- **Clock Class:** 248 freilaufend (keine Referenz), 7/14 Holdover, 52/58/187/193 degradiert.
- **Sync zu selten:** weniger als die Hälfte der erwarteten Sync-Nachrichten; möglicher Paketverlust oder IGMP-Problem.
- **PTP-Zeit 1970:** Grandmaster nicht an Echtzeit gebunden. Für Sync kein Problem; für Zeitstempel GM an GPS/NTP anbinden.
- **Mehrere Domains / PTPv1 + PTPv2:** zur Information; mit Dante-AES67-Modus erscheinen beide.

## Protokoll (Langzeitüberwachung) {#kayit}

Überwacht das Netz für eine gewählte Zeit und speichert das Ergebnis: z. B. 15 Minuten, 1 Stunde oder über Nacht.

1. **● Protokoll…** klicken.
2. **Dauer** (5 Minuten – 24 Stunden oder **Bis ich stoppe**), **Übersichtsintervall** (jede Sekunde – jede Minute), **Dateityp** und **Ordner** wählen.
3. **● Protokoll starten** klicken. Ist das Mithören aus, startet es zuerst.

- Während der Aufzeichnung zeigt die Schaltfläche die Zeit (**■ 12:08**), die untere Zeile Zeit und Ordner. Ein Klick beendet das Protokoll vorzeitig.
- Nach Ablauf endet das Protokoll, **das Mithören läuft weiter**. Mithören stoppen oder Programm schließen beendet das Protokoll ebenfalls und schreibt die Dateien.
- **Text (.log):** wird laufend geschrieben; bei einem unerwarteten Ende bleibt das Protokoll bis dahin erhalten. Jede Zeile hat Datum-Zeit, Art (EREIGNIS, ACHTUNG, PROBLEM, BEENDET, ÜBERSICHT) und Text. Am Ende steht eine Übersicht pro Domain.
- **Excel (.xlsx):** wird am Ende geschrieben, vier Blätter:

| Blatt | Inhalt |
|---|---|
| Übersicht | Beginn / Ende, Nachrichten gesamt, Anzahl Warnungen; pro Domain gesehene Grandmaster, Zeit ohne Master und mit Konflikt, Sync/s min / Mittel / max, maximaler Jitter |
| Zeitverlauf | Im gewählten Intervall pro Domain: Grandmaster, P1/P2, Class, Sync/s, Announce/s, Abweichung, Jitter, Master und Clients, Status (Problemzeilen farbig) |
| Ereignisse | Ereignisprotokoll, Beginn und Ende der Warnungen |
| Geräte | Alle während des Protokolls gesehenen PTP-Geräte, zuerst / zuletzt gesehen und Nachrichtenzahlen |

- Wechselt der gewählte Grandmaster, steht im Ereignisprotokoll "Gewählter Grandmaster gewechselt: alt → neu, Abw.: vorher / nachher"; während einer Aufzeichnung auch in .log und Excel, und im Zeitverlauf kommt eine blaue Zeile dazu. Die Zeile erscheint spätestens nach 3 Sekunden.
- Ändern sich nur Zahlen in einer Warnung (z. B. Sync-Rate), zählt sie als eine Warnung; nur Beginn und Ende werden geschrieben.
- Standardordner: **Dokumente\Technoscope\PTP-Protokolle**. Der Dateiname enthält die Startzeit (z. B. `PTP_Protokoll_2026-12-14_101500.xlsx`).
- Bei langen Protokollen (Stunden) ein Intervall von 10 s oder mehr wählen, damit die Excel-Datei klein bleibt.

## Master-Modus (Simulator) {#master}

Macht den Computer vorübergehend zum PTPv2-Grandmaster, wenn vor Ort noch keiner vorhanden ist: sendet Announce, Sync und Follow_Up und beantwortet Delay_Req mit Delay_Resp.

1. Zuerst Mithören starten.
2. Profil (AES67, ST 2059-2, IEEE 1588 Standard), Domain, Priority 1/2 und Class wählen.
3. **Master starten** klicken und die Warnung bestätigen.

- Standard **P1 250 / Class 248**: ein echter Grandmaster im Netz gewinnt.
- Erscheint ein besserer Master, wird das Programm **passiv** und sendet nicht mehr (BMCA).
- Das Senden endet, wenn das Mithören stoppt oder das Programm geschlossen wird.

> **Nur für Tests und Labor.** Software-Zeitstempel lassen die Uhr um Hunderte Mikrosekunden schwanken. Nicht im Live-Netz verwenden. Dante-Geräte nutzen standardmäßig PTPv1 und folgen diesem Modus nur mit aktiviertem AES67-Modus.


## Aktualisierung {#guncelleme}

Beim Start prüft das Programm einmal im Internet, ob es eine neue Version gibt. Ohne Internet wird nichts angezeigt.

- Gibt es eine neue Version, erscheint im Kopfbereich statt "by Kamil Özgen · Technoscope" ein gelber Link: **Neue Version vX.Y verfügbar · Aktualisieren**.
- Nach einem Klick fragt das Programm nach. Mit **Ja** lädt es die neue Version in denselben Ordner, startet sie und löscht die alte exe.
- Das Programm installiert nie etwas von selbst. Ohne Klick ändert sich nichts.
- Läuft das Mithören oder der Master-Modus, zuerst stoppen.
- Ihre Einstellungen bleiben erhalten.
- Liegt das Programm in einem Ordner ohne Schreibrecht, öffnet sich die Release-Seite im Browser; dort die neue Zip-Datei laden.
- Der Link **Nach Updates suchen** oben rechts prüft jederzeit und meldet auch, wenn es keine neue Version oder keine Verbindung gibt.
- Die Schaltfläche **Desktop-Verknüpfung** unten rechts legt "PTP Monitor" auf den Desktop. Nach einem Update öffnet sie von selbst die neue Version.
- Das Programm öffnet sich nie zweimal: ein erneuter Klick auf die Verknüpfung holt das offene Fenster nach vorn.
- Ist **Schließen: neben der Uhr weiterlaufen** angekreuzt, läuft das Programm nach dem Schließen neben der Uhr weiter. Ein Klick auf das Symbol holt das Fenster zurück; Rechtsklick: **Beenden**.
- **Mit Windows starten** legt eine Aufgabe in der Aufgabenplanung an, daher erscheint beim Anmelden keine Rechteabfrage. Mit **Beim Windows-Start neben der Uhr starten** startet es ohne Fenster. Das Mithören beginnt nicht von selbst.

## Fehlersuche {#sorunlar}

- **Keine Nachrichten:** Richtige Karte gewählt? Bei IGMP-Snooping: ist ein Querier aktiv? Liegt PTP in einem anderen VLAN? Wurde die Firewall-Regel angelegt (als Administrator starten)?
- **Port belegt:** Bei laufendem Dante Controller / DVS das Kästchen ankreuzen. Das Programm schreibt den Namen der belegenden Anwendung ins Protokoll.
- **Nur Clients sichtbar:** Der Master liegt evtl. in einem anderen VLAN oder der Switch leitet Announce/Sync nicht an diesen Port weiter.
- **Große Abweichung:** Eventuell geht die Uhr dieses Computers falsch, nicht der Grandmaster. Nur zum Vergleich.
- Für Fragen und Feedback den Link **Kontakt** im Programm nutzen.
