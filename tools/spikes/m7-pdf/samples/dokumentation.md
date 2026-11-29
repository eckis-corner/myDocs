---
titel: Haus-Dokumentation Gartenstraße 12
untertitel: Heizung, Wasser, Strom und Wartung
autor: Daniel Muster
datum: 29.11.2026
fassung: 3
kapitelNeueSeite: true
inhaltsverzeichnis: 3
nummerierung: true
deckblatt: true
mitgeltende: true
aenderungsverzeichnis: true
tabellenGebaendert: true
leereKapitelAusblenden: false
tabellenstil: myDocs Table
fassung.1: 12.03.2025; Daniel Muster; Erste Fassung nach dem Einzug
fassung.2: 04.10.2025; Anna Muster; Heizung ergänzt, Wartungsvertrag verlinkt
fassung.3: 29.11.2026; Daniel Muster; Zählerstände und Notfallnummern
dokument.7f3c2a10-0000-4000-8000-000000000001: Wartungsvertrag Heizung Müller GmbH; 15.01.2025
dokument.7f3c2a10-0000-4000-8000-000000000002: Gebäudeversicherung Police 2025; 02.01.2025
dokument.7f3c2a10-0000-4000-8000-000000000003: Bedienungsanleitung Gastherme; 12.03.2025
eintrag.policyNumber: GV-4711-0815
---

# Überblick {#ueberblick}

Diese Dokumentation beschreibt die Haustechnik des Hauses **Gartenstraße 12**. Sie ist für alle im Haushalt gedacht und für Handwerker, die zum ersten Mal kommen. Wichtige Stellen sind ==markiert==, Tasten wie ++Strg+P++ zum Drucken stehen so im Text.

Die Gebäudeversicherung läuft unter der Nummer {{Eintrag.policyNumber}}; die Police liegt als [[dokument:7f3c2a10-0000-4000-8000-000000000002|Gebäudeversicherung]] in myDocs. Bei einem Wasserschaden gilt zuerst Kapitel [[kapitel:wasser]].

> Im Notfall: Hauptwasserhahn zu, Sicherungen raus, dann anrufen. Die Nummern stehen in [[kapitel:notfall]].

## Räume und Zähler {#zaehler}

Alle Zähler sitzen im Keller, Raum K2, links neben der Treppe. Die Stände werden jedes Jahr am 31. Dezember abgelesen[^ablesen].

| Zähler | Nummer | Stand 31.12.2025 | Einheit |
|:---|:---|---:|:---|
| Strom Haushalt | 1ESY1160612345 | 18.452 | kWh |
| Strom Wärmepumpe | 1ESY1160698765 | 6.120 | kWh |
| Gas | 7-GZ-2019-004711 | 31.877,4 | m³ |
| Wasser | WZ 22-0815 | 1.204,3 | m³ |
| Wärmemengenzähler | WMZ-3311 | 52,7 | MWh |

## Schlüssel

- Haustür: drei Schlüssel, einer beim Nachbarn
- Keller: ein Schlüssel am Brett in der Küche
  - Ersatz im Tresor
  - Code für den Tresor siehe myLife
- Garage: Handsender und ein Schlüssel

# Heizung {#heizung}

Die Gastherme (Baujahr 2019) heizt und bereitet Warmwasser. Die Wartung macht die Müller GmbH einmal im Jahr im September, siehe [[dokument:7f3c2a10-0000-4000-8000-000000000001|Wartungsvertrag]] und [[dokument:7f3c2a10-0000-4000-8000-000000000003|Bedienungsanleitung]].

![Gasverbrauch je Monat 2025](verbrauch.png?breite=80)

## Druck prüfen

1. Display am Gerät ablesen, Soll ist **1,5 bis 2,0 bar**.
2. Liegt der Druck unter 1,0 bar:
   1. Füllschlauch am Hahn unten links anschließen.
   2. Langsam auffüllen, bis 1,8 bar erreicht sind.
3. Störung quittieren mit der Taste ++Reset++ (3 Sekunden halten).

## Einstellungen

Die Heizkurve ist auf Neigung 1,2 und Niveau +2 eingestellt[^kurve]. Nachtabsenkung von 22 bis 5 Uhr.

```
Heizkurve:   1,2
Niveau:      +2 K
Absenkung:   22:00 – 05:00, 16 °C
Warmwasser:  50 °C, Legionellen Mo 03:00
```

### Sommerbetrieb

Ab Mai auf „nur Warmwasser“ stellen, ab Oktober wieder auf „Winter“.

# Wasser {#wasser}

Der Hauptwasserhahn ist im Keller K2 hinter dem Wasserzähler. Absperrventile gibt es je Bad unter dem Waschtisch. Der Wasserenthärter braucht alle acht Wochen Regeneriersalz (25 kg, Tabletten).

## Leitungen

Die Leitungen sind Kupfer (Bestand 1978) und im Bad oben seit 2021 Kunststoff-Verbundrohr. ~~Bleileitungen~~ gibt es keine mehr, das hat der Installateur 2021 bestätigt.

# Strom {#strom}

Der Zählerschrank hängt im Flur EG. Die Belegung der Sicherungen steht innen in der Tür; eine Kopie ist hier:

| Sicherung | Kreis | Absicherung |
|---|---|---|
| F1 | Küche Herd | 3 × 16 A |
| F2 | Küche Steckdosen | 16 A |
| F3 | Bad EG | 16 A, FI 30 mA |
| F4 | Wohnzimmer | 16 A |
| F5 | Obergeschoss Licht | 10 A |
| F6 | Obergeschoss Steckdosen | 16 A |
| F7 | Keller und Waschmaschine | 16 A |
| F8 | Garage, Außensteckdose | 16 A, FI 30 mA |
| F9 | Wärmepumpe (eigener Zähler) | 3 × 20 A |

## Photovoltaik

Geplant für 2027, noch nichts installiert.

# Wartung und Termine {#wartung}

Mehr zur Wiedervorlage steht unter <https://mydocs.eckis-corner.de>. Die Termine selbst führt myDocs als Vorgänge.

| Was | Wann | Wer |
|---|---|---|
| Heizungswartung | September | Müller GmbH |
| Schornsteinfeger | Juni | Bezirksschornsteinfeger |
| Rauchmelder prüfen | März | selbst |
| Enthärter Salz | alle 8 Wochen | selbst |
| Dachrinne reinigen | November | selbst |

# Notfall {#notfall}

| Fall | Nummer |
|---|---|
| Gasgeruch (Stadtwerke, 24 h) | 0800 123 45 67 |
| Heizung (Müller GmbH) | 089 765 43 21 |
| Wasserrohrbruch (Notdienst) | 0800 987 65 43 |
| Versicherung (Schaden melden) | 0800 111 22 33 |

# Offene Punkte

[^ablesen]: Die Stände trägt man in myDocs am Eintrag „Stromvertrag“ bzw. „Gasvertrag“ ein, damit die Abschläge geprüft werden können.
[^kurve]: Eingestellt bei der Wartung im September 2025, vorher Neigung 1,4.
