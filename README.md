# StaatsbladBladwijzers – versie 1.0

Onafhankelijke Nederlandstalige Windows-applicatie die automatisch aanklikbare, hiërarchische bladwijzers toevoegt aan PDF-bestanden van het Belgisch Staatsblad en andere wetteksten. Dit is geen officiële overheidstoepassing.

## Download en gebruik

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

### Resultaten van de veiligheidscontrole via VirusTotal

Het uitvoerbare bestand StaatsbladBladwijzers.exe werd op 23 december 2026 gecontroleerd via VirusTotal.

- Antivirusdetecties: 1 op 69.
- Beveiligingsleverancier: Bkav Pro.
- Detectiemelding: W32.Malware.DA43DAFF.
- Geen malwaredetecties, IDS- of Sigma-detecties in de getoonde gedragsanalyse. Wel werden technische gedragsindicatoren vastgesteld die nader onderzoek vereisen.

De ontwikkelaar heeft vastgesteld dat Bkav Pro ook bij andere door hem ontwikkelde applicaties vergelijkbare waarschuwingen geeft.

Mogelijk betreft het een foutieve detectie (false positive). Dit kan echter niet met zekerheid worden vastgesteld.

**Rechtstreeks VirusTotal-analyserapport:**

https://www.virustotal.com/gui/file/8b3eb92b140bf6e35fdc725571495121d74657b2edb7e152340f1b7c46082289

**SHA-256-controlegetal:**

`8b3eb92b140bf6e35fdc725571495121d74657b2edb7e152340f1b7c46082289`

### Aanvullende informatie voor gebruikers van AVG Antivirus

AVG Antivirus kan bij het eerste gebruik de uitvoering tijdelijk onderbreken om een aanvullende veiligheidsanalyse uit te voeren.

Uit de praktijkervaring van de ontwikkelaar blijkt dat dergelijke controles bij zijn zelf ontwikkelde applicaties doorgaans ongeveer 30 seconden duren, waarna AVG de uitvoering toelaat.

Laat deze controle volledig afronden en schakel uw antivirusbeveiliging niet uit.

### Algemene veiligheidsopmerking

Geen enkele antiviruscontrole biedt een absolute veiligheidsgarantie. De analyseresultaten kunnen in de toekomst wijzigen. Gebruikers worden aangemoedigd om zelf een actuele veiligheidscontrole uit te voeren en de geldende beveiligingsvoorschriften te respecteren.



## Disclaimer – afwijzing van aansprakelijkheid

De applicatie wordt aangeboden in de staat waarin zij zich bevindt (as is), zonder uitdrukkelijke of stilzwijgende garantie inzake werking, betrouwbaarheid, veiligheid, volledigheid, nauwkeurigheid of geschiktheid voor een bepaald doel. Downloaden, bewaren, uitvoeren en gebruiken gebeurt op eigen risico en onder eigen verantwoordelijkheid.

Voor zover wettelijk toegestaan zijn de ontwikkelaar en degene die de applicatie ter beschikking stelt niet aansprakelijk voor rechtstreekse of onrechtstreekse schade door het downloaden, gebruiken of niet kunnen gebruiken van de applicatie, waaronder gegevensverlies, bestandsbeschadiging, systeemschade, technische storingen, beveiligingsincidenten, onjuiste of ontbrekende bladwijzers, verkeerde juridische interpretaties, financiële, materiële of immateriële schade en beslissingen op basis van de resultaten.

Dit is uitsluitend een technisch hulpmiddel, geen juridisch advies. Bladwijzers hebben geen officiële juridische waarde. Raadpleeg steeds de authentieke officiële publicaties. Er wordt geen garantie gegeven op ondersteuning, updates, foutcorrecties of blijvende beschikbaarheid. Niets in deze disclaimer beperkt aansprakelijkheid waar dat wettelijk niet is toegestaan of beperkt rechten die de softwarelicentie verleent.

## Broncode en licentie

De applicatie wordt aangeboden onder GNU AGPL-3.0. Zie LICENSE, THIRD-PARTY-NOTICES.md en BUILD.md. De toepasselijke rechten en voorwaarden van externe bibliotheken blijven gelden.
