# StaatsbladBladwijzers – versie 1.0.1 (testversie)

Onafhankelijke Nederlandstalige Windows-applicatie die automatisch aanklikbare, hiërarchische bladwijzers toevoegt aan PDF-bestanden van het Belgisch Staatsblad en andere wetteksten. Dit is geen officiële overheidstoepassing.

> **Testversie:** de nieuwe build is geslaagd, maar niet volledig onafhankelijk gevalideerd. Zie de veiligheidsinformatie hieronder.

## Download en gebruik

[![Download StaatsbladBladwijzers](https://img.shields.io/badge/DOWNLOAD-STAATSBLADBLADWIJZERS%201.0.1-brightgreen?style=for-the-badge)](https://github.com/jurinfo-eric/StaatsbladBladwijzers/releases/download/v1.0.1/StaatsbladBladwijzers.exe)

Download uitsluitend `StaatsbladBladwijzers.exe` via Releases. De applicatie is bedoeld voor Windows x64 en wordt volgens de projectinstellingen zelfstandig gepubliceerd, zonder afzonderlijke .NET-installatie. Een PDF-lezer is nodig om het resultaat te bekijken.

1. Controleer het EXE-bestand met uw antivirussoftware en open het alleen als u de herkomst vertrouwt.
2. Dubbelklik op het bestand, lees het startscherm en kies **Doorgaan (Enter)**.
3. Kies via **Bladeren...** een PDF-bestand.
4. Kies de opslagmap. Standaard wordt dezelfde map gebruikt als die van het invoerbestand. U kunt de map na afloop automatisch laten openen.
5. Stel desgewenst de maximale bladwijzerlengte in (40–1000 tekens, standaard 256).
6. Kies **Enkel analyseren** om de gevonden structuur te bekijken zonder een nieuwe PDF te maken.
7. Kies **Bladwijzers aanmaken** om een nieuwe PDF te genereren. U kunt de voortgang volgen en annuleren.
8. Bekijk **Gevonden structuur**, **Aangemaakte bestanden** en **Logboek**. Dubbelklik op het resultaat om het te openen. Gebruik het bladwijzerpaneel van uw PDF-lezer.

## Functionaliteit en beperkingen

De herkenning omvat de inhoudsopgave, hoofdrubrieken, overheidsdiensten, akten (wetten, besluiten, decreten, ordonnanties), berichten, wettelijke bekendmakingen, rechtbanken, vredegerechten, boeken, titels, hoofdstukken, afdelingen, onderafdelingen en artikelen. De Nederlandstalige versie krijgt voorrang; anderstalige akten, berichten en instanties kunnen aanvullend worden opgenomen. Bladwijzers verwijzen naar de betreffende PDF-pagina.

Het origineel blijft behouden. Het resultaat heet bijvoorbeeld `Staatsblad_bladwijzer.pdf`. Bij een bestaande naam wordt een volgnummer toegevoegd. Bestaande bladwijzers worden uitsluitend in de nieuwe PDF vervangen. De PDF-verwerking gebeurt lokaal; voor deze verwerking is geen internetverbinding nodig.

De herkenning berust op tekstpatronen en is niet foutloos. Bladwijzers kunnen ontbreken, dubbel voorkomen, verkeerd zijn ingedeeld of naar een verkeerde pagina verwijzen. Afwijkende lay-outs, beschadigde of beveiligde PDF's kunnen problemen geven. Er is geen ingebouwde OCR voor scans zonder tekstlaag. Controleer het resultaat altijd en bewaar het origineel.

## Windows SmartScreen en antivirus

Microsoft Defender SmartScreen kan bij het downloaden of starten waarschuwen of de uitvoering blokkeren, bijvoorbeeld bij een onbekende uitgever, ontbrekende digitale ondertekening of onvoldoende bestandsreputatie. Antivirussoftware kan het EXE-bestand eveneens als verdacht aanmerken of in quarantaine plaatsen. Een melding kan vals-positief zijn, maar mag niet automatisch als zodanig worden beschouwd. Schakel beveiligingsvoorzieningen niet uit en voer het bestand bij twijfel niet uit.

U kunt het publieke EXE-bestand aanvullend laten controleren via https://www.virustotal.com. Een gunstig resultaat biedt geen absolute veiligheidsgarantie. Geüploade bestanden kunnen met beveiligingspartners worden gedeeld; upload geen vertrouwelijke documenten. Vraag in een professionele omgeving vooraf toestemming aan de IT-verantwoordelijke en respecteer het beveiligingsbeleid.

### Veiligheidscontrole van versie 1.0.1 (23 december 2026)

- VirusTotal: 1 van 67 beveiligingsleveranciers meldde een detectie, Bkav Pro (W32.Malware.525C0414).
- Volgens de ontwikkelaar heeft AVG het bestand na aanvullende controle toegelaten.
- NuGet-audit van directe en indirecte pakketten: geen kwetsbare pakketten gemeld door de gebruikte bron.
- SHA-256: `38cc13a2c7817d4f9f82429a7e2e8712957570f34aa491991eabddc12fd854ae`
- [VirusTotal-rapport van versie 1.0.1](https://www.virustotal.com/gui/file/38cc13a2c7817d4f9f82429a7e2e8712957570f34aa491991eabddc12fd854ae).

Een vals-positieve detectie is mogelijk, maar niet vastgesteld. De scan is geen garantie van veiligheid. De applicatie gebruikt een PdfPig-prerelease. De verwerking van PDF's moet met vertrouwde bestanden worden getest; de specifieke correctie voor [CVE-2026-150677](https://github.com/advisories/GHSA-5h2j-f7p2-ffcx) is nog niet onafhankelijk bevestigd. Gebruik geen onbekende of verdachte PDF's. Schakel beveiligingssoftware niet uit.

### Resultaten van de oorspronkelijke VirusTotal-controle (versie 1.0)

Het oorspronkelijke EXE-bestand werd volgens de getoonde resultaten op 23 december 2026 door 1 van 69 antivirusleveranciers gemarkeerd: Bkav Pro, W32.Malware.DA43DAFF. De getoonde gedragsanalyse vermeldde geen malware-, IDS- of Sigma-detecties, maar wel technische indicatoren die niet volledig verklaard zijn. De ontwikkelaar meldt soortgelijke Bkav-meldingen bij andere eigen applicaties. Een vals-positieve detectie is mogelijk, maar niet bewezen.

- [Oorspronkelijk VirusTotal-rapport](https://www.virustotal.com/gui/file/8b3eb92b140bf6e35fdc725571495121d74657b2edb7e152340f1b7c46082289)
- SHA-256 van het oorspronkelijke EXE-bestand: `8b3eb92b140bf6e35fdc725571495121d74657b2edb7e152340f1b7c46082289`.

Deze resultaten gelden uitsluitend voor dat bestand, **niet** voor de nieuwe versie 1.0.1. Een nieuwe compilatie moet afzonderlijk worden gecontroleerd. De oorspronkelijke versie gebruikt een niet langer ondersteunde .NET 8-runtime; tevens is voor PdfPig 0.1.16 een mogelijk crashprobleem gemeld (CVE-2026-150677). Zie [BUILD.md](BUILD.md). Gebruik de originele EXE niet als nieuwe release.

### Aanvullende informatie voor gebruikers van AVG Antivirus

AVG kan bij eerste gebruik de uitvoering tijdelijk onderbreken. Volgens de ontwikkelaar duren dergelijke controles bij zijn applicaties doorgaans ongeveer 30 seconden, waarna AVG ze toelaat. Laat de controle afronden, schakel de beveiliging niet uit en voer een geblokkeerd of verdacht bestand niet uit zonder nader onderzoek.

Geen enkele antiviruscontrole biedt absolute veiligheid; resultaten kunnen wijzigen.

## Disclaimer – afwijzing van aansprakelijkheid

De applicatie wordt aangeboden in de staat waarin zij zich bevindt (as is), zonder uitdrukkelijke of stilzwijgende garantie inzake werking, betrouwbaarheid, veiligheid, volledigheid, nauwkeurigheid of geschiktheid voor een bepaald doel. Downloaden, bewaren, uitvoeren en gebruiken gebeurt op eigen risico en onder eigen verantwoordelijkheid.

Voor zover wettelijk toegestaan zijn de ontwikkelaar en degene die de applicatie ter beschikking stelt niet aansprakelijk voor rechtstreekse of onrechtstreekse schade door het downloaden, gebruiken of niet kunnen gebruiken van de applicatie, waaronder gegevensverlies, bestandsbeschadiging, systeemschade, technische storingen, beveiligingsincidenten, onjuiste of ontbrekende bladwijzers, verkeerde juridische interpretaties, financiële, materiële of immateriële schade en beslissingen op basis van de resultaten.

Dit is uitsluitend een technisch hulpmiddel, geen juridisch advies. Bladwijzers hebben geen officiële juridische waarde. Raadpleeg steeds de authentieke officiële publicaties. Er wordt geen garantie gegeven op ondersteuning, updates, foutcorrecties of blijvende beschikbaarheid. Niets in deze disclaimer beperkt aansprakelijkheid waar dat wettelijk niet is toegestaan of beperkt rechten die de softwarelicentie verleent.

## Broncode en licentie

De applicatie wordt aangeboden onder GNU AGPL-3.0-only, onder voorbehoud dat de rechthebbende met die licentie instemt. De broncode van de release en de bijbehorende bibliotheken moet kosteloos en overeenkomstig de licentie beschikbaar blijven. Zie LICENSE, THIRD-PARTY-NOTICES.md en BUILD.md. De toepasselijke rechten en voorwaarden van externe bibliotheken blijven gelden.
