# Externe bibliotheken — versie 1.0.1 (testkandidaat)

Deze lijst is voorbereid op 23 december 2026; De aangetroffen kennisgevingen en NuGet-metadata zijn gebundeld in THIRD-PARTY-LICENSES. De volledigheid van alle upstream notices en de beschikbaarheid van de volledige overeenkomstige broncode zijn nog niet onafhankelijk bevestigd. Zie het auditrapport en AFHANKELIJKHEDEN-V1.0.md voor de oorspronkelijke release.

| Component | Versie (vastgelegd of verwacht) | Licentie en bron |
|---|---|---|
| iText Core, Commons en Bouncy Castle adapter | 8.0.6 | AGPL-3.0, [broncode van tag 8.0.6](https://github.com/itext/itext-dotnet/tree/8.0.6); [release](https://github.com/itext/itext-dotnet/releases/tag/8.0.6) |
| PdfPig | 0.1.17-alpha-202612210020-7f8a4 (testversie) | Apache-2.0, [pakket](https://www.nuget.org/packages/PdfPig/0.1.17-alpha-202612210020-7f8a4); [bronproject](https://github.com/UglyToad/PdfPig), [exacte commit volgens NuGet-metadata](https://github.com/UglyToad/PdfPig/tree/7f8a471a20a8d06d18a72a698aff2a119e64395c) |
| BouncyCastle.Cryptography | 2.7.0 | Bouncy Castle License (gebaseerd op MIT); bevat ook Apache-2.0-onderdelen. [Pakket](https://www.nuget.org/packages/BouncyCastle.Cryptography/2.7.0), [broncommit](https://github.com/bcgit/bc-csharp/tree/4007498b13582d90ee1eda5d9920c324428b98b3) |
| Newtonsoft.Json | 13.0.1 | MIT, [bron](https://github.com/JamesNK/Newtonsoft.Json/tree/ae9fe44e1323e91bcbd185ca1a14099fba7c021f) |
| System.Private.Uri | 4.3.2 | [NuGet-pakket](https://www.nuget.org/packages/System.Private.Uri/4.3.2); controleer exacte licentie |
| Microsoft .NET en Windows Desktop | 10.0.16 | [Runtime](https://github.com/dotnet/runtime), [Windows Forms](https://github.com/dotnet/winforms); licenties en Third Party Notices uit exacte runtimepacks behouden |
| Microsoft.Extensions en oudere System-pakketten | zie nieuw lockbestand en runtime-inventaris | bron- en licentiegegevens uit de exacte NuGet-pakketten behouden |

iText: copyright (c) 1998–2026 Apryse Group NV, zoals aangetroffen in de oorspronkelijke iText 8.0.6 DLL. De bestaande Producer-regel in PDF's wordt niet verwijderd; de nieuwe code voegt afzonderlijke copyright- en licentievelden toe. Dit moet in een werkelijk gegenereerde PDF worden gecontroleerd. [iText AGPL-voorwaarden](https://www.itextpdf.com/how-buy/AGPLv3-license).

De tekst van AGPL en Apache-2.0 staat in LICENSE en LICENSE-APACHE-2.0. Deze teksten alleen zijn niet de volledige verzameling auteursrechtvermeldingen. Bewaar ook bijvoorbeeld iText LICENSE.md en NOTICE_styledxmlparser.txt, BouncyCastle LICENSE.md, Newtonsoft LICENSE.md en Microsoft LICENSE.TXT/THIRD-PARTY-NOTICES.TXT waar deze in de exacte pakketten voorkomen. Controleer ook de nuspec-licentievelden en broncommit voor pakketten zonder losse licentie. Neem de definitieve verzameling op in een map THIRD-PARTY-LICENSES naast het EXE-downloadasset via de repository/tag.

Bij distributie onder AGPL §6(d): bied de volledige overeenkomstige broncode (inclusief relevante bouwbestanden en de benodigde AGPL-bibliotheekbroncode) aan met gelijkwaardige kosteloze toegang. Bij verwijzingen naar externe servers moeten de exacte bronversies toegankelijk blijven zolang het EXE beschikbaar is. Bewaar desgewenst een eigen kopie van de benodigde bronarchieven en hun licenties; een generieke link naar de hoofdbranch is onvoldoende. Niet alle runtime- of permissieve pakketten hebben dezelfde broncodeverplichting; hun eigen licenties en notices gelden wel. Zie https://www.gnu.org/licenses/agpl-3.0.html.

De SDK-versie bij de geslaagde build was 10.0.405. Microsoft runtimepacks vermelden commit 70751fcf866e05a69b085a8d9e233b5da81aef80 ([bron](https://github.com/dotnet/dotnet/tree/70751fcf866e05a69b085a8d9e233b5da81aef80)). Zie packages.lock.json. De verzameling bevat de oorspronkelijke, ongewijzigde licentieteksten en nuspec-bestanden die het controlescript vond.
