// SPDX-License-Identifier: AGPL-3.0-only
// Licentie: zie LICENSE. Gewijzigd 2026-12-23: metadata, licentievermelding en veiligheidsinformatie.
// =====================================================================================
//  Bladwijzers - Belgisch Staatsblad / wetteksten   (C# / .NET 10 / Windows Forms)
//  Omzetting van het Python-script "staatsbladartikel.py".
//
//  Wat doet het programma?
//  1. U kiest een PDF (bv. een Staatsblad-uitgave of een wettekst).
//  2. Het doorzoekt de tekst naar: de overheidsdienst (bovenste bladwijzer), het opschrift van een wet/besluit/decreet ("akte":
//     datum + naam), Boek, Titel, Hoofdstuk, Afdeling, Onderafdeling en Artikel.
//     Niveaus die niet voorkomen worden overgeslagen.
//  3. Het verwerkt ENKEL het Nederlandstalige gedeelte: de taal van een akte volgt uit het
//     woord na de datum (Wet / Loi / Gesetz ...), de taal van een artikel uit de tekst
//     erna (woordenteller met Nederlandse/Franse functiewoorden), en instantienamen
//     (Federale Overheidsdienst / Service public federal ...) kondigen een taalwissel aan.
//  4. Het maakt geneste bladwijzers (het linkerpaneel van een PDF-lezer) en bewaart de PDF
//     als <naam>_bladwijzer.pdf. Bestaande bladwijzers in het origineel worden vervangen.
//     Bestaat het bestand al, dan komt er _1, _2, ... bij: er wordt nooit overschreven.
//
//  Benodigde bibliotheken (NuGet, staan in StaatsbladBladwijzers.csproj):
//    - PdfPig  (tekst lezen)                          - Apache-2.0
//    - itext   (bladwijzers schrijven in de PDF)      - AGPL-3.0
//    - itext.bouncy-castle-adapter (nodig voor itext)
// =====================================================================================

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using ITPdf = iText.Kernel.Pdf;
using ITNav = iText.Kernel.Pdf.Navigation;
using Pig = UglyToad.PdfPig;

namespace StaatsbladBladwijzers
{
    internal static class Program
    {
        [STAThread]
        private static void Main()
        {
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            Application.SetHighDpiMode(HighDpiMode.PerMonitorV2);

            using (var start = new StartScherm())
            {
                if (start.ShowDialog() != DialogResult.OK) return;
            }
            Application.Run(new HoofdVenster());
        }
    }

    internal static class Thema
    {
        public const string Versie = "1.0.1";
        public static readonly Color Donker = Color.FromArgb(24, 43, 77);
        public static readonly Color Accent = Color.FromArgb(0, 102, 153);
        public static readonly Color Licht = Color.FromArgb(244, 246, 250);
    }

    // ---------------------------------------------------------------------------------
    //  Gegevensklassen
    // ---------------------------------------------------------------------------------
    internal sealed class Kop
    {
        public string Niveau;
        public string Titel;
        public int Pagina;      // 0-gebaseerd
        public string Nummer;
        public int Regel;       // regelnummer op de pagina (voor de volgorde)
    }

    internal sealed class Analyseresultaat
    {
        public List<Kop> Koppen = new List<Kop>();
        public List<string> Waarschuwingen = new List<string>();
        public int AantalPaginas;
        public int TaalWissels;
        public int OvergeslagenTaal;
    }

    internal sealed class Resultaat
    {
        public string PdfPad;
        public long PdfBytes;
        public int Aantal;
    }

    // ---------------------------------------------------------------------------------
    //  Structuurherkenning (vertaling van extract_headings en bijhorende hulpfuncties)
    // ---------------------------------------------------------------------------------
    internal static class Structuur
    {
        // Volgorde van GROOT (buitenste bladwijzer) naar KLEIN (binnenste bladwijzer)
        public static readonly string[] Hierarchie =
            { "sectie", "dienst", "rubriek", "instantie", "akte", "bericht", "boek", "titel",
              "hoofdstuk", "afdeling", "onderafdeling", "artikel" };

        // Niveaus met dezelfde rang zijn "broers" (bv. akte en bericht onder een dienst)
        private static readonly Dictionary<string, int> Rang = new Dictionary<string, int>
        {
            { "sectie", 0 }, { "dienst", 1 }, { "rubriek", 1 }, { "instantie", 2 }, { "akte", 2 },
            { "bericht", 2 }, { "boek", 3 }, { "titel", 4 }, { "hoofdstuk", 5 },
            { "afdeling", 6 }, { "onderafdeling", 7 }, { "artikel", 8 }
        };
        private const int AantalRangen = 9;

        private static readonly Dictionary<string, string> Labels = new Dictionary<string, string>
        {
            { "sectie", "" },
            { "dienst", "" },
            { "rubriek", "" },
            { "instantie", "" },
            { "bericht", "" },
            { "akte", "" },
            { "boek", "Boek" },
            { "titel", "Titel" },
            { "hoofdstuk", "Hoofdstuk" },
            { "afdeling", "Afdeling" },
            { "onderafdeling", "Onderafdeling" },
            { "artikel", "Art." }
        };

        private const string Ordinaal =
            @"(?:bis|ter|quater|quinquies|sexies|septies|octies|novies|decies|undecies|duodecies)?";
        private const string Nummer = @"([0-9]+(?:/[0-9]+)?" + Ordinaal + @"|[IVXLCDM]+)";
        private const string Maanden =
            @"(?:JANUARI|FEBRUARI|MAART|APRIL|MEI|JUNI|JULI|AUGUSTUS|SEPTEMBER|OKTOBER|NOVEMBER|DECEMBER" +
            @"|JANVIER|F[EÉ]VRIER|MARS|AVRIL|MAI|JUIN|JUILLET|AO[UÛ]T|SEPTEMBRE|OCTOBRE" +
            @"|NOVEMBRE|D[EÉ]CEMBRE|JANUAR|FEBRUAR|M[AÄ]RZ|AUGUST|DEZEMBER)";

        private const string Streep = @"[-–—]";

        private static readonly Dictionary<string, Regex> Patronen = new Dictionary<string, Regex>
        {
            { "akte", new Regex(@"^([0-9]{1,2}(?:e|er|ste)?\.?\s+" + Maanden + @"\s+[0-9]{4})\.?\s*" + Streep + @"\s*(.*)$") },
            { "boek", new Regex(@"^(?:BOEK|Boek)\s+" + Nummer + @"\s*[.:]?\s*" + Streep + @"?\s*(.*)$") },
            { "titel", new Regex(@"^(?:TITEL|Titel)\s+" + Nummer + @"\s*[.:]?\s*" + Streep + @"?\s*(.*)$") },
            { "hoofdstuk", new Regex(@"^(?:HOOFDSTUK|Hoofdstuk)\s+" + Nummer + @"\s*[.:]?\s*" + Streep + @"?\s*(.*)$") },
            { "afdeling", new Regex(@"^(?:AFDELING|Afdeling)\s+" + Nummer + @"\s*[.:]?\s*" + Streep + @"?\s*(.*)$") },
            { "onderafdeling", new Regex(@"^(?:ONDERAFDELING|Onderafdeling)\s+" + Nummer + @"\s*[.:]?\s*" + Streep + @"?\s*(.*)$") },
            { "artikel", new Regex(@"^(?:Art\.|ART\.|Artikel|ARTIKEL)\s*" + Nummer + @"\.?\s*(.*)$") }
        };

        // Kop-/voettekstregels en losse paginanummers worden genegeerd
        private static readonly Regex NegeerRegel = new Regex(@"BELGISCH STAATSBLAD|MONITEUR BELGE|^\s*[0-9]+\s*$");

        // Regels die met een aanhalingsteken beginnen zijn meestal een citaat uit een ANDERE wet
        private const string Aanhalingstekens = "\"'“”‘’„‟″«‹";

        private const RegexOptions Opt = RegexOptions.IgnoreCase | RegexOptions.CultureInvariant;

        private static readonly Regex NlMarkers = new Regex(
            @"^(Federale Overheidsdienst|Federaal Agentschap|Federale Overheidsdiensten" +
            @"|Vlaamse overheid|Vlaamse Gemeenschap|Grondwettelijk Hof" +
            @"|Wetgevende Kamers|Kamer van volksvertegenwoordigers" +
            @"|Gemeenschaps- en Gewestregeringen|Waalse overheid|Waalse Gewest" +
            @"|Brussels Hoofdstedelijk Gewest|Gemeenschappelijke Gemeenschapscommissie)", Opt);

        private static readonly Regex FrMarkers = new Regex(
            @"^(Service public f[ée]d[ée]ral|Agence f[ée]d[ée]rale|Chambres l[ée]gislatives" +
            @"|Chambre des repr[ée]sentants|Cour constitutionnelle|Gouvernement wallon" +
            @"|Communaut[ée] fran[çc]aise|R[ée]gion wallonne|R[ée]gion de Bruxelles-Capitale" +
            @"|Commission communautaire)", Opt);

        private static readonly Regex DeMarkers = new Regex(
            @"(F[öo0]derale?r?\s*[ÖO0]|Verfassungsgerichtshof|K[öo]niglich(?:er|en)? Erlass" +
            @"|Deutsche [ÜU]bersetzung)", Opt);

        // Einde van een (mogelijk over meerdere regels lopend) opschrift
        private static readonly Regex EindeOpschrift = new Regex(
            @"(Koning der Belgen|Roi des Belges|K[öo]nig der Belgier|Aan allen die|A tous,)", Opt);

        private static readonly string[] NlAkteTrefwoorden =
        {
            "wet", "koninklijk besluit", "ministerieel besluit", "besluit",
            "decreet", "ordonnantie", "omzendbrief", "arrest", "protocol",
            "overeenkomst", "verdrag", "beschikking", "reglement", "grondwet",
            "programmawet", "bijzondere wet"
        };

        private static readonly string[] FrAkteTrefwoorden =
        {
            "loi", "arrete royal", "arrêté royal", "arrete ministeriel",
            "arrêté ministériel", "arrete", "arrêté", "decret", "décret",
            "ordonnance", "circulaire", "protocole", "convention", "règlement",
            "reglement", "loi-programme", "loi speciale", "loi spéciale"
        };

        private static readonly string[] DeAkteTrefwoorden =
        {
            "gesetz", "königlicher erlass", "koniglicher erlass", "erlass",
            "ministerialerlass", "dekret", "verordnung"
        };

        private static readonly HashSet<string> NlFunctiewoorden = new HashSet<string>
        {
            "de", "het", "een", "van", "bij", "wordt", "worden", "artikel", "wet",
            "wetboek", "dezelfde", "hetzelfde", "zelfde", "vervangen", "ingevoegd",
            "gewijzigd", "opgeheven", "woorden", "woord", "volgt", "luidt", "leden",
            "lid", "paragraaf", "volgende", "aangevuld", "toegevoegd", "tot", "voor",
            "met", "door", "niet", "deze", "dit", "die", "dat", "of", "en", "in",
            "op", "zijn", "is", "als", "onder", "tussen", "na", "uit", "aan",
            "wetten", "betreffende", "houdende", "gelet", "vermeld"
        };

        private static readonly HashSet<string> FrFunctiewoorden = new HashSet<string>
        {
            "le", "la", "les", "des", "du", "de", "dans", "article", "articles",
            "loi", "meme", "memes", "même", "mêmes", "modifie", "modifié",
            "modifiée", "modifiés", "modifiées", "insere", "inséré", "insérée",
            "abroge", "abrogé", "abrogée", "abroges", "abrogés", "remplace",
            "remplacé", "remplacée", "mots", "alinea", "alinéa", "alineas",
            "alinéas", "suivant", "suivants", "complete", "complété", "complétée",
            "ainsi", "est", "sont", "par", "pour", "avec", "sans", "cette", "ces",
            "qui", "que", "ou", "et", "au", "aux", "un", "une", "code", "suit"
        };

        private static readonly Regex WoordPatroon = new Regex(
            "[a-zàâäéèêëïîôöùûüç']+", Opt);

        private const int MaxVervolgregels = 8;

        // Overheidsdienst boven een akte in de tekst zelf, bv. "FEDERALE OVERHEIDSDIENST BINNENLANDSE ZAKEN"
        // gevolgd door een regel "[C - 2026/007479]". Enkel dan is het een kop (niet in de inhoudsopgave).
        private static readonly Regex DienstStart = new Regex(
            @"^(Federale Overheidsdienst|Federaal Agentschap|Vlaamse overheid|Waalse overheid|Waals Gewest" +
            @"|Brussels Hoofdstedelijk Gewest|Franse Gemeenschap|Duitstalige Gemeenschap" +
            @"|Ministerie van de Franse Gemeenschap|Ministerie van de Duitstalige Gemeenschap|Vlaamse Gemeenschap" +
            @"|Grondwettelijk Hof|Wetgevende Kamers|Kamer van volksvertegenwoordigers|Gemeenschaps- en Gewestregeringen" +
            @"|Gemeenschappelijke Gemeenschapscommissie|Gewestelijke Overheidsdienst|Raad van State|Nationale Bank van Belgi|Gewestelijk Agentschap)", Opt);
        private static readonly Regex CRegel = new Regex(@"^\[\s*(?:C\s*[-\u2212\u2013\u2014]\s*)?[0-9]{4}/[0-9]+\s*\]");
        private static readonly Regex RefNummer = new Regex(@"([0-9]{4}/[0-9]+)");

        // Hoofdindeling van een Staatsblad: eerst de inhoudsopgave, dan de eigenlijke tekst in delen
        private static readonly Regex InhoudKop = new Regex(@"^INHOUD(\s+SOMMAIRE)?$");
        private static readonly Regex[] SectieKoppen =
        {
            new Regex(@"^WETTEN, DECRETEN, ORDONNANTIES EN VERORDENINGEN(\s.*)?$"),
            new Regex(@"^ANDERE BESLUITEN(\s.*)?$"),
            new Regex(@"^OFFICI[E\u00CB]LE BERICHTEN(\s.*)?$"),
            new Regex(@"^GEMEENSCHAPS- EN GEWESTREGERINGEN(\s.*)?$"),
            new Regex(@"^WETTELIJKE BEKENDMAKINGEN EN VERSCHILLENDE BERICHTEN(\s.*)?$")
        };
        private static readonly string[] SectieTitels =
        {
            "Wetten, decreten, ordonnanties en verordeningen",
            "Andere besluiten",
            "Offici\u00EBle berichten",
            "Gemeenschaps- en Gewestregeringen",
            "Wettelijke bekendmakingen en verschillende berichten"
        };

        private static string ZoekSectie(string regel)
        {
            string k = regel.Trim();
            if (InhoudKop.IsMatch(k)) return "Inhoud";
            for (int x = 0; x < SectieKoppen.Length; x++)
                if (SectieKoppen[x].IsMatch(k)) return SectieTitels[x];
            return null;
        }

        private static readonly Regex EindeMetVoegwoord = new Regex(@"\b(en|de|van|voor|der|het|op|in)$", Opt);

        private static readonly Regex DuitseKop = new Regex(@"^(Gemeinschafts-|Wallonische Region|Deutschsprachige|Ministerium der)", Opt);
        private static readonly Regex AndereTaalKop = new Regex(@"^(Service public|Gouvernement|Minist[e\u00E8]re|R[e\u00E9]gion|Communaut[e\u00E9])", Opt);
        private static readonly Regex GebiedKop = new Regex(@"^(Vlaamse Gemeenschap|Franse Gemeenschap|Duitstalige Gemeenschap|Gemeenschaps- en Gewestregeringen|Waals Gewest)$", Opt);
        private static readonly Regex RefKop = new Regex(@"^\[\s*[0-9]{4}/[0-9]+\s*\]$");
        private static readonly HashSet<string> KleineWoorden = new HashSet<string>
            { "en", "van", "de", "het", "voor", "der", "op", "in", "et", "du", "des", "la", "le", "les", "au", "aux", "\u00E0" };
        private static readonly HashSet<string> KorteVoegwoorden = new HashSet<string>
            { "en", "of", "tot", "noch", "dan", "ofwel", "et", "ou" };

        // Opschrift van een akte uit de Franse/Duitse kolom herkent men aan "p." of "S." in plaats van "bl."
        private static readonly Regex AndereKolom = new Regex(@",\s*(?:p|S)\.\s*[0-9]+\.?\s*$");

        // Franse of Duitse maandnamen (Nederlands: JANUARI, FEBRUARI, MAART, APRIL, MEI, JUNI, JULI, AUGUSTUS, ...)
        private static readonly Regex AndereMaand = new Regex(
            @"(JANVIER|F[E\u00C9]VRIER|MARS|AVRIL|MAI|JUIN|JUILLET|AO[U\u00DB]T|SEPTEMBRE|OCTOBRE|NOVEMBRE|D[E\u00C9]CEMBRE|JANUAR|FEBRUAR|M[A\u00C4]RZ|DEZEMBER|AUGUST)\b");

        // Einde van een opschrift in de inhoudsopgave: ", bl. 55166."
        private static readonly Regex BlEinde = new Regex(@",\s*bl\.\s*[0-9]+\.?\s*$");

        // Beginwoorden van lopende tekst (niet meer van het opschrift)
        private static readonly Regex BerichtOpener = new Regex(
            @"^(Bij|Overeenkomstig|In uitvoering|Het|De|Een|Er|Gelet|Op|Naar|Wordt|Worden|Mevrouw|Mevr|Mijnheer|Aan|Wij|Ter|Voor|Met|Tot|Verschillende|Dit|Deze|Daar|Gezien|Aangezien|Niveau)\b");

        // Rubrieken in "Wettelijke bekendmakingen en verschillende berichten" (aan te vullen indien nodig)
        private static readonly KeyValuePair<string, Regex>[] Rubrieken =
        {
            new KeyValuePair<string, Regex>("Bewindvoerders", new Regex(@"^Bewindvoerders$", Opt)),
            new KeyValuePair<string, Regex>("Faillissement", new Regex(@"^Faillissement(en)?$", Opt)),
            new KeyValuePair<string, Regex>("Gerechtelijke ontbinding", new Regex(@"^Gerechtelijke ontbinding$", Opt)),
            new KeyValuePair<string, Regex>("Gerechtelijke reorganisatie", new Regex(@"^Gerechtelijke reorganisatie$", Opt)),
            new KeyValuePair<string, Regex>("Onbeheerde nalatenschap", new Regex(@"^Onbeheerde nalatenschap(pen)?$", Opt)),
            new KeyValuePair<string, Regex>("Collectieve schuldenregeling", new Regex(@"^Collectieve schuldenregeling$", Opt)),
            new KeyValuePair<string, Regex>("Vennootschappen", new Regex(@"^Vennootschappen$", Opt)),
            new KeyValuePair<string, Regex>("Verenigingen", new Regex(@"^Verenigingen$", Opt)),
            new KeyValuePair<string, Regex>("Stichtingen", new Regex(@"^Stichtingen$", Opt))
        };

        // Rechtbanken en vredegerechten in alle talen: wat maar in een taal bestaat moet ook opgenomen worden
        private static readonly Regex NlInstantie = new Regex(
            @"^(Vredegerecht|Ondernemingsrechtbank|Nederlandstalige ondernemingsrechtbank|Rechtbank van eerste aanleg|Politierechtbank|Arbeidsrechtbank|Familie- en jeugdrechtbank|Hof van beroep|Arbeidshof|Justice de paix|Tribunal|Cour d[eu]|Friedensgericht|Unternehmensgericht|Gericht erster Instanz|Polizeigericht|Arbeitsgericht|Familiengericht|Berufungsgericht|Arbeitsgerichtshof)\b", Opt);
        // lopende tekst (geen naam van een rechtbank): werkwoorden en voorzetsels van een zin
        private static readonly Regex InstantieZin = new Regex(
            @"\b(a|ont|est|sont|par|rendu|jugement|ordonnance|vonnis|beschikking|heeft|werd|wordt|is|ist|hat|wurde)\b", Opt);
        private static readonly Regex InstantieKomma = new Regex(@",\s*(afdeling|division|abteilung)\s+[\p{L}\- ]+$", Opt);

        private static string ZoekRubriek(string regel)
        {
            string k = regel.Trim();
            foreach (var r in Rubrieken) if (r.Value.IsMatch(k)) return r.Key;
            return null;
        }

        private static string ZoekInstantie(string regel)
        {
            string k = regel.Trim();
            if (k.Length > 75 || k.IndexOf(';') >= 0 || k.IndexOf(':') >= 0 || k.EndsWith(",", StringComparison.Ordinal)) return null;
            if (!NlInstantie.IsMatch(k)) return null;
            if (k.IndexOf(',') >= 0 && !InstantieKomma.IsMatch(k)) return null;
            if (InstantieZin.IsMatch(k)) return null;
            if (k.StartsWith("Justice de paix", StringComparison.OrdinalIgnoreCase)
                && k.IndexOf("canton", StringComparison.OrdinalIgnoreCase) < 0) return null;
            return Regex.Replace(Regex.Replace(k, @"\s+", " "), @"[.\s]+$", "");
        }

        private static string Inkorten(string titel, int maxTitel)
        {
            return titel.Length > maxTitel ? titel.Substring(0, maxTitel - 1).TrimEnd() + "..." : titel;
        }

        // HOOFDLETTERS -> gewone hoofdletters ("FEDERALE OVERHEIDSDIENST JUSTITIE" -> "Federale Overheidsdienst Justitie")
        private static string TitelCase(string d)
        {
            if (d != d.ToUpperInvariant() || !Regex.IsMatch(d, "[A-Z\u00C0-\u00DD]")) return d;
            string[] woorden = d.Split(' ');
            for (int w = 0; w < woorden.Length; w++)
            {
                string orig = woorden[w];
                if (Regex.IsMatch(orig, @"[.0-9]")) continue;
                string laag = orig.ToLowerInvariant();
                if (w > 0 && KleineWoorden.Contains(laag)) { woorden[w] = laag; continue; }
                woorden[w] = Regex.Replace(laag, @"(^|-)(\p{L})",
                    m => m.Groups[1].Value + m.Groups[2].Value.ToUpperInvariant());
            }
            return string.Join(" ", woorden);
        }

        private static List<string> SchoonDelen(List<string> delen, bool behoudFr)
        {
            var uit = new List<string>();
            foreach (string ruw in delen)
            {
                string d = ruw.Trim();
                int em = d.IndexOf(" \u2014 ", StringComparison.Ordinal);
                if (em > 0) d = Regex.Replace(d.Substring(0, em).Trim(), @"\.$", "");   // tweetalige kop: enkel het Nederlandse deel
                if (d.Length == 0 || DuitseKop.IsMatch(d) || (!behoudFr && AndereTaalKop.IsMatch(d)) || RefKop.IsMatch(d)) continue;
                d = TitelCase(d);
                if (uit.Count > 0 && string.Equals(uit[uit.Count - 1], d, StringComparison.OrdinalIgnoreCase)) continue;
                uit.Add(d);
            }
            var zonder = uit.Where(x => !GebiedKop.IsMatch(x)).ToList();
            return zonder.Count > 0 ? zonder : uit;
        }

        private static string VoegSamen(List<string> delen0, bool behoudFr = false)
        {
            List<string> delen = SchoonDelen(delen0, behoudFr);
            if (delen.Count == 0) return "";
            string r = delen[0];
            for (int d = 1; d < delen.Count; d++)
            {
                string nxt = delen[d];
                bool kleineLetter = nxt.Length > 0 && char.IsLower(nxt[0]);
                if (r.EndsWith("-", StringComparison.Ordinal) && kleineLetter)
                    r = r.Substring(0, r.Length - 1) + nxt;
                else if (kleineLetter || EindeMetVoegwoord.IsMatch(r) || r.EndsWith(",", StringComparison.Ordinal)
                         || Regex.IsMatch(nxt, @"^(en|et|und)\s", RegexOptions.IgnoreCase))
                    r = r + " " + nxt;
                else
                    r = r + " - " + nxt;
            }
            r = Regex.Replace(r, @"\s+", " ").Trim();
            r = Regex.Replace(r, @" (En|Et|Und|Van|De|Voor|Der) ", m => m.Value.ToLowerInvariant());
            r = Regex.Replace(r, @"\b(Vlaamse|Waalse) Overheid\b", "$1 overheid");
            r = Regex.Replace(r, @"\bBelgie\b", "Belgi\u00EB");
            r = Regex.Replace(r, @"\bFinancien\b", "Financi\u00EBn");
            return r;
        }

        // "wetgevin-" + "gen" -> "wetgevingen"; "Pensioen-" + "en Levens..." blijft "Pensioen- en Levens..."
        private static string VoegRegelsSamen(string a, string b)
        {
            if (a.EndsWith("-", StringComparison.Ordinal) && b.Length > 0 && char.IsLower(b[0]))
            {
                string eerste = Regex.Split(b, @"[\s,.;:]")[0].ToLowerInvariant();
                if (!KorteVoegwoorden.Contains(eerste)) return a.Substring(0, a.Length - 1) + b;
            }
            return (a + " " + b).Trim();
        }

        private sealed class DienstRes
        {
            public string Titel;   // null = dienst uit de Franse kolom (overslaan)
            public int I;
            public bool ViaC;
            public string Ref;
        }

        private sealed class TitelRes
        {
            public string Titel;
            public int I;
        }

        private static bool IsBerichtRegel(string r, bool inhoud = false, bool naC = false)
        {
            return r.Length > 0 && IsKopKandidaat(r) && !Patronen["akte"].IsMatch(r) && !CRegel.IsMatch(r)
                && !(DienstStart.IsMatch(r) && !naC && !(inhoud && BlEinde.IsMatch(r)))
                && !NlMarkers.IsMatch(r) && !FrMarkers.IsMatch(r) && !DeMarkers.IsMatch(r) && ZoekSectie(r) == null;
        }

        private static readonly Regex EindeMetVoegwoordTaal = new Regex(
            @"\b(en|de|van|voor|der|het|op|in|et|du|des|la|le|les|au|aux|pour|d['\u2019]|l['\u2019])$|\s\u00E0$", Opt);

        private static readonly Regex FrOpener = new Regex(
            @"^(Par|Le|La|Les|Vu|Au|Aux|Conform|En application|Dans|Madame|Monsieur|Sur|Consid|Il|L['\u2019]|Num[e\u00E9]ro)\b");

        private static bool EindigtOpVoegwoordOfStreep(string t, bool neutraal)
        {
            return t.EndsWith("-", StringComparison.Ordinal) || t.EndsWith("\u2013", StringComparison.Ordinal)
                || t.EndsWith("\u2014", StringComparison.Ordinal) || t.EndsWith(",", StringComparison.Ordinal)
                || (neutraal ? EindeMetVoegwoordTaal : EindeMetVoegwoord).IsMatch(t);
        }

        private static bool HeeftStreep(string t)
        {
            return t.IndexOf(" \u2014 ", StringComparison.Ordinal) >= 0 || t.EndsWith(".", StringComparison.Ordinal);
        }

        // Titel van een kort bericht (zonder datum) na "[C - ...]", bv. "Personeel. - Ontslag"
        private static TitelRes LeesBerichtTitel(List<string> regels, int i, int n, bool neutraal)
        {
            if (i >= n) return null;
            string eerste = regels[i].Trim();
            if (!IsBerichtRegel(eerste, false, true)) return null;
            if (!neutraal && ClassificeerTaalTekst(eerste) == "fr") return null;
            string titel = eerste;
            int j = i + 1;
            for (int extra = 0; extra < 2 && j < n && (!HeeftStreep(titel) || titel.EndsWith("-", StringComparison.Ordinal)); extra++)
            {
                string vol = regels[j].Trim();
                if (neutraal && Regex.IsMatch(vol, @"^Num[e\u00E9]ro unique")) { titel = titel + " " + vol; j++; break; }
                if (!IsBerichtRegel(vol) || BerichtOpener.IsMatch(vol) || (neutraal && FrOpener.IsMatch(vol))) break;
                bool wrap = EindigtOpVoegwoordOfStreep(titel, neutraal) || vol.StartsWith("(", StringComparison.Ordinal);
                bool kort = extra == 0 && titel.Length <= 60 && vol.Length <= 60 && !vol.EndsWith(".", StringComparison.Ordinal);
                if (!wrap && !kort) break;
                titel = wrap ? VoegRegelsSamen(titel, vol) : titel + " - " + vol;
                j++;
            }
            titel = Regex.Replace(titel, @"\s+", " ");
            titel = Regex.Replace(titel, @"[.\s]+$", "");
            return new TitelRes { Titel = titel, I = j };
        }

        // Bericht in de inhoudsopgave: "Personeel. - Ontslag, bl. 55159." (mogelijk over 2-3 regels)
        private static TitelRes LeesInhoudBericht(List<string> regels, int i0, int n)
        {
            var delen = new List<string>();
            for (int j = i0; j < n && j < i0 + 5; j++)
            {
                string r = regels[j].Trim();
                if (!IsBerichtRegel(r, true)) return null;
                delen.Add(r);
                string samen = string.Join(" ", delen);
                if (BlEinde.IsMatch(samen))
                {
                    delen[delen.Count - 1] = BlEinde.Replace(delen[delen.Count - 1], "");
                    if (delen.Count > 1 && Regex.IsMatch(r, @"^bl\.\s*[0-9]+\.?$")) delen.RemoveAt(delen.Count - 1);
                    delen[delen.Count - 1] = Regex.Replace(delen[delen.Count - 1], @",\s*$", "");
                    string titel = delen[0];
                    for (int d = 1; d < delen.Count; d++) titel = VoegRegelsSamen(titel, delen[d]);
                    titel = Regex.Replace(titel, @"\s+", " ");
                    titel = Regex.Replace(titel, @"[.\s]+$", "");
                    return new TitelRes { Titel = titel, I = j + 1 };
                }
            }
            return null;
        }

        // Regels[i-1] is de huidige regel. Een dienst staat ofwel vlak voor een "[C - ...]"-regel (volledige tekst),
        // ofwel vlak voor het opschrift van een akte of bericht (inhoudsopgave). "inhoud" = we zijn in de inhoudsopgave.
        private static DienstRes ZoekDienst(List<string> regels, int i, int n, bool inhoud)
        {
            string eerste = regels[i - 1].Trim();
            if (!DienstStart.IsMatch(eerste) && !(inhoud && AndereTaalKop.IsMatch(eerste))) return null;
            if (BlEinde.IsMatch(eerste)) return null;   // een bericht in de inhoudsopgave ("Raad van State. - ..., bl. 55159.")
            var delen = new List<string> { eerste };
            for (int k = 0; k < 4; k++)
            {
                int idx = i + k;
                if (idx >= n) break;
                string s = regels[idx].Trim();
                if (CRegel.IsMatch(s))
                    return new DienstRes { Titel = VoegSamen(delen, inhoud), I = idx + 1, ViaC = true, Ref = RefNummer.Match(s).Groups[1].Value };
                Match mAkte = Patronen["akte"].Match(s);
                if (mAkte.Success)
                {
                    int tmp = idx + 1;
                    string besch = VerzamelVervolgtekst(regels, ref tmp, n, mAkte.Groups[2].Value.Trim(), inhoud);
                    if (AndereKolom.IsMatch(besch)) return new DienstRes { Titel = null, I = idx };   // dienst uit de Franse kolom
                    return new DienstRes { Titel = VoegSamen(delen, inhoud), I = idx };
                }
                if (s.Length == 0 || BlEinde.IsMatch(s)) break;
                delen.Add(s);
            }

            // Inhoudsopgave: dienst gevolgd door korte berichten ("Rechterlijke Orde, bl. 55158.")
            if (inhoud)
            {
                int m = 1;
                while (m < delen.Count)
                {
                    string d = delen[m];
                    if ((d.Length > 0 && char.IsLower(d[0])) || DienstStart.IsMatch(d) || DuitseKop.IsMatch(d)
                        || AndereTaalKop.IsMatch(d) || GebiedKop.IsMatch(d)
                        || (d.Length <= 40 && !Regex.IsMatch(d, @"[.,\u2014\u2013-]"))) m++;
                    else break;
                }
                int start = i + m - 1;
                string samen = "";
                for (int j = start; j < n && j < start + 5; j++)
                {
                    samen += (samen.Length > 0 ? " " : "") + regels[j].Trim();
                    if (BlEinde.IsMatch(samen))
                        return new DienstRes { Titel = VoegSamen(delen.GetRange(0, m), true), I = start };
                }
            }
            return null;
        }

        // ---- Taalbepaling ----
        public static string ClassificeerAkteTaal(string beschrijving)
        {
            string stuk = beschrijving.Trim().ToLowerInvariant();
            foreach (var t in NlAkteTrefwoorden) if (stuk.StartsWith(t, StringComparison.Ordinal)) return "nl";
            foreach (var t in FrAkteTrefwoorden) if (stuk.StartsWith(t, StringComparison.Ordinal)) return "fr";
            foreach (var t in DeAkteTrefwoorden) if (stuk.StartsWith(t, StringComparison.Ordinal)) return "de";
            return null;
        }

        public static string ClassificeerTaalTekst(string tekst)
        {
            int nl = 0, fr = 0;
            foreach (Match m in WoordPatroon.Matches(tekst))
            {
                string w = m.Value.ToLowerInvariant();
                if (NlFunctiewoorden.Contains(w)) nl++;
                if (FrFunctiewoorden.Contains(w)) fr++;
            }
            if (nl == fr) return null;
            return nl > fr ? "nl" : "fr";
        }

        private static string DetecteerTaal(string regel, string huidige)
        {
            string k = regel.Trim();
            if (k.Length == 0) return huidige;
            if (NlMarkers.IsMatch(k)) return "nl";
            if (FrMarkers.IsMatch(k)) return "fr";
            if (DeMarkers.IsMatch(k)) return "de";
            return huidige;
        }

        private static bool IsKopKandidaat(string regel)
        {
            regel = regel.Trim();
            if (regel.Length == 0) return false;
            if (Aanhalingstekens.IndexOf(regel[0]) >= 0) return false;
            if (NegeerRegel.IsMatch(regel)) return false;
            return true;
        }

        // Breidt de beschrijving uit met de volgende regel(s) die er duidelijk bij horen
        private static string VerzamelVervolgtekst(List<string> regels, ref int i, int n, string beschrijving, bool neutraal = false)
        {
            int maxRuw = neutraal ? 900 : 256 + 60;
            int maxRegels = neutraal ? 14 : MaxVervolgregels;
            int extra = 0;
            while (extra < maxRegels && i < n && beschrijving.Length < maxRuw)
            {
                if (BlEinde.IsMatch(beschrijving) || AndereKolom.IsMatch(beschrijving)) break;   // opschrift in de inhoudsopgave is volledig ("..., bl. 55166.")
                string volgende = regels[i].Trim();
                if (BerichtOpener.IsMatch(volgende) || (neutraal && FrOpener.IsMatch(volgende))) break;   // lopende tekst begint, opschrift is volledig
                if (volgende.Length == 0) break;
                if (EindeOpschrift.IsMatch(volgende)) break;
                if (NlMarkers.IsMatch(volgende) || FrMarkers.IsMatch(volgende) || DeMarkers.IsMatch(volgende)) break;
                if (!IsKopKandidaat(volgende)) break;
                if (Patronen.Values.Any(p => p.IsMatch(volgende))) break;
                string taalRegel = ClassificeerTaalTekst(volgende);
                if (!neutraal && taalRegel != null && taalRegel != "nl") break;
                beschrijving = VoegRegelsSamen(beschrijving, volgende);
                i++;
                extra++;
            }
            return beschrijving;
        }

        // ---- Hoofdfunctie: koppen zoeken in de tekst (per pagina een lijst regels) ----
        public static void ZoekKoppen(List<List<string>> paginas, int maxTitel, Analyseresultaat res)
        {
            string huidigeTaal = "nl";
            string laatsteDienst = null, laatsteSectie = null, laatsteRubriek = null, laatsteInstantie = null;
            int laatsteInstPag = -1, laatsteInstRegel = -99;
            bool verwachtBericht = false;
            string huidigeRef = null;
            var gedekt = new HashSet<string>();
            string wettelijkeTitel = SectieTitels[4];

            for (int pagina = 0; pagina < paginas.Count; pagina++)
            {
                var regels = paginas[pagina];
                if (regels == null || regels.Count == 0) continue;
                int i = 0;
                int n = regels.Count;
                while (i < n)
                {
                    string ruweRegel = regels[i];
                    i++;
                    int start = i - 1;

                    string nieuweTaal = DetecteerTaal(ruweRegel, huidigeTaal);
                    if (nieuweTaal != huidigeTaal)
                    {
                        res.TaalWissels++;
                        huidigeTaal = nieuweTaal;
                    }

                    string sectie = ZoekSectie(ruweRegel);
                    if (sectie != null)
                    {
                        if (sectie != laatsteSectie)
                        {
                            res.Koppen.Add(new Kop { Niveau = "sectie", Titel = sectie, Pagina = pagina, Nummer = "", Regel = start });
                            laatsteSectie = sectie;
                            laatsteDienst = null; laatsteRubriek = null; laatsteInstantie = null;
                        }
                        verwachtBericht = false; huidigeRef = null;
                        continue;
                    }

                    // Wettelijke bekendmakingen: enkel rubriek en rechtbank/vredegerecht als bladwijzer
                    if (laatsteSectie == wettelijkeTitel)
                    {
                        string rub = ZoekRubriek(ruweRegel);
                        if (rub != null)
                        {
                            if (rub != laatsteRubriek)
                            {
                                res.Koppen.Add(new Kop { Niveau = "rubriek", Titel = rub, Pagina = pagina, Nummer = "", Regel = start });
                                laatsteRubriek = rub; laatsteInstantie = null;
                            }
                            continue;
                        }
                        string inst = ZoekInstantie(ruweRegel);
                        if (inst != null)
                        {
                            string sleutel = Regex.Replace(inst.ToLowerInvariant(), "^nederlandstalige ", "");
                            bool dubbel = sleutel == laatsteInstantie && pagina == laatsteInstPag && i - laatsteInstRegel <= 5;
                            if (!dubbel)
                            {
                                res.Koppen.Add(new Kop { Niveau = "instantie", Titel = Inkorten(inst, maxTitel), Pagina = pagina, Nummer = "", Regel = start });
                            }
                            laatsteInstantie = sleutel; laatsteInstPag = pagina; laatsteInstRegel = i;
                        }
                        continue;
                    }

                    DienstRes dienst = ZoekDienst(regels, i, n, laatsteSectie == "Inhoud");
                    if (dienst != null)
                    {
                        i = dienst.I;
                        huidigeRef = dienst.Ref;
                        verwachtBericht = true;   // in de inhoudsopgave volgen nu eventueel korte berichten
                        if (dienst.Titel == null) continue;
                        if (dienst.Titel != laatsteDienst)
                        {
                            res.Koppen.Add(new Kop { Niveau = "dienst", Titel = Inkorten(dienst.Titel, maxTitel), Pagina = pagina, Nummer = "", Regel = start });
                            laatsteDienst = dienst.Titel;
                        }
                        if (dienst.ViaC)   // kort bericht zonder datum onder deze dienst
                        {
                            TitelRes b = LeesBerichtTitel(regels, i, n, false);
                            if (b != null)
                            {
                                res.Koppen.Add(new Kop { Niveau = "bericht", Titel = Inkorten(b.Titel, maxTitel), Pagina = pagina, Nummer = "", Regel = start });
                                if (!string.IsNullOrEmpty(huidigeRef)) { gedekt.Add(huidigeRef); huidigeRef = null; }
                                i = b.I;
                            }
                        }
                        continue;
                    }

                    if (laatsteSectie == "Inhoud" && verwachtBericht)   // bericht in de inhoudsopgave: "..., bl. 55159."
                    {
                        TitelRes ib = LeesInhoudBericht(regels, i - 1, n);
                        if (ib != null)
                        {
                            res.Koppen.Add(new Kop { Niveau = "bericht", Titel = Inkorten(ib.Titel, maxTitel), Pagina = pagina, Nummer = "", Regel = start });
                            i = ib.I;
                            continue;
                        }
                    }

                    string kandidaat = ruweRegel.Trim();
                    if (!IsKopKandidaat(kandidaat)) continue;

                    foreach (string niveau in Hierarchie)
                    {
                        if (!Patronen.ContainsKey(niveau)) continue;
                        Match m = Patronen[niveau].Match(kandidaat);
                        if (!m.Success) continue;

                        verwachtBericht = false;
                        string nummer = m.Groups[1].Value;
                        string beschrijving = m.Groups[2].Value.Trim();
                        bool inInhoud = laatsteSectie == "Inhoud";
                        beschrijving = VerzamelVervolgtekst(regels, ref i, n, beschrijving, inInhoud && niveau == "akte");

                        if (niveau == "akte")
                        {
                            if (AndereKolom.IsMatch(beschrijving)) { res.OvergeslagenTaal++; break; }
                            // Inhoudsopgave: de Nederlandse kolom eindigt op "bl." (ook als de tekst zelf Frans is)
                            if (!(inInhoud && BlEinde.IsMatch(beschrijving)))
                            {
                                if (AndereMaand.IsMatch(nummer)) { res.OvergeslagenTaal++; break; }   // Franse of Duitse maandnaam
                                string herkend = ClassificeerAkteTaal(beschrijving);
                                if (herkend == null) herkend = ClassificeerTaalTekst(beschrijving);
                                if (herkend != null && herkend != "nl")
                                {
                                    res.OvergeslagenTaal++;
                                    break;
                                }
                            }
                        }

                        if (niveau == "artikel")
                        {
                            string taalArtikel = ClassificeerTaalTekst(beschrijving);
                            if (taalArtikel != null && taalArtikel != "nl")
                            {
                                res.OvergeslagenTaal++;
                                break;
                            }
                        }

                        string label = Labels[niveau];
                        string titel = label.Length > 0 ? (label + " " + nummer).Trim() : nummer;
                        if (niveau != "artikel" && beschrijving.Length > 0)
                            titel += " - " + beschrijving;
                        titel = Inkorten(titel, maxTitel);

                        res.Koppen.Add(new Kop { Niveau = niveau, Titel = titel, Pagina = pagina, Nummer = nummer, Regel = start });
                        if (niveau == "akte" && !string.IsNullOrEmpty(huidigeRef)) { gedekt.Add(huidigeRef); huidigeRef = null; }
                        break;
                    }
                }
            }
            VulAanMetAndereTalen(paginas, res, maxTitel, gedekt);
        }

        // ---- Tweede doorloop: berichten/akten die niet in het Nederlands bestaan (of waarvan de Nederlandse
        //      versie niet herkend werd). Elk "[C - jjjj/nnnnnn]"-nummer krijgt exact een bladwijzer, bij voorkeur
        //      de Nederlandse versie. ----
        private static readonly Regex RefRegel = new Regex(@"^\[\s*(?:C\s*[-\u2212\u2013\u2014]\s*)?([0-9]{4}/[0-9]+)\s*\]");
        private static readonly Regex FrKopRegel = new Regex(
            @"^(SERVICE PUBLIC|MINIST[E\u00C8]RE|R[E\u00C9]GION|REGION|GOUVERNEMENT|COMMUNAUT|CONSEIL|BANQUE|AGENCE|CHAMBRE|COUR |INSTITUT |SPF )", Opt);

        private static List<string> KoppDienstRegels(List<string> regels, int j)
        {
            var uit = new List<string>();
            for (int k = j - 1; k >= 0 && uit.Count < 3; k--)
            {
                string t = regels[k].Trim();
                bool ok = t.Length >= 4 && t == t.ToUpperInvariant() && Regex.IsMatch(t, "[A-Z\u00C0-\u00DD]")
                    && !t.EndsWith(".", StringComparison.Ordinal) && !Regex.IsMatch(t, @"\b[A-Z]\.\s")
                    && t.IndexOf('*') < 0 && t.IndexOf(" \u2014 ", StringComparison.Ordinal) < 0
                    && !NegeerRegel.IsMatch(t) && ZoekSectie(t) == null && !CRegel.IsMatch(t);
                if (!ok) break;
                uit.Insert(0, t);
            }
            if (uit.Count == 0)   // dienst staat enkele regels hoger (opschrift tussen dienst en referentie)
            {
                for (int k = j - 1; k >= 0 && k >= j - 6; k--)
                {
                    string t = regels[k].Trim();
                    if (DienstStart.IsMatch(t) && t == t.ToUpperInvariant()) return new List<string> { t };
                }
            }
            return uit;
        }

        private static void VulAanMetAndereTalen(List<List<string>> paginas, Analyseresultaat res, int maxTitel, HashSet<string> gedekt)
        {
            string sectie = null;
            var groepen = new Dictionary<string, List<int[]>>();
            var volgorde = new List<string>();
            for (int pagina = 0; pagina < paginas.Count; pagina++)
            {
                var regels = paginas[pagina];
                if (regels == null) continue;
                for (int j = 0; j < regels.Count; j++)
                {
                    string sec = ZoekSectie(regels[j]);
                    if (sec != null) { sectie = sec; continue; }
                    if (sectie == null || sectie == "Inhoud" || sectie == SectieTitels[4]) continue;
                    Match m = RefRegel.Match(regels[j].Trim());
                    if (!m.Success || gedekt.Contains(m.Groups[1].Value)) continue;
                    string nr = m.Groups[1].Value;
                    if (!groepen.ContainsKey(nr)) { groepen[nr] = new List<int[]>(); volgorde.Add(nr); }
                    groepen[nr].Add(new[] { pagina, j });
                }
            }

            var nieuw = new List<List<Kop>>();
            foreach (string nr in volgorde)
            {
                // kies de beste taalversie: Nederlands, anders onbekend, anders Frans
                int[] beste = null;
                int besteScore = 9;
                foreach (int[] pl in groepen[nr])
                {
                    var r0 = paginas[pl[0]];
                    string tekst = (pl[1] + 1 < r0.Count ? r0[pl[1] + 1] : "") + " " + (pl[1] + 2 < r0.Count ? r0[pl[1] + 2] : "");
                    string taal = ClassificeerTaalTekst(tekst);
                    bool kopFr = pl[1] > 0 && FrKopRegel.IsMatch(r0[pl[1] - 1].Trim());
                    int score = taal == "nl" ? 0 : (taal == "fr" || kopFr) ? 2 : 1;
                    if (score < besteScore) { besteScore = score; beste = pl; }
                }
                var regels = paginas[beste[0]];
                int n = regels.Count, j = beste[1], pg = beste[0];
                List<string> dr = KoppDienstRegels(regels, j);
                var groep = new List<Kop>();
                if (dr.Count > 0)
                {
                    string dTitel = VoegSamen(dr, true);
                    dTitel = Regex.Replace(dTitel, @"\bMinistere\b", "Minist\u00E8re");
                    dTitel = Regex.Replace(dTitel, @"\bCommunaute\b", "Communaut\u00E9");
                    dTitel = Regex.Replace(dTitel, @"\bRegion\b", "R\u00E9gion");
                    groep.Add(new Kop { Niveau = "dienst", Titel = Inkorten(dTitel, maxTitel), Pagina = pg, Nummer = "", Regel = j - dr.Count });
                }
                string eerste = j + 1 < n ? regels[j + 1].Trim() : "";
                if (eerste.Length == 0) continue;
                Match ma = Patronen["akte"].Match(eerste);
                if (ma.Success)
                {
                    int tmp = j + 2;
                    string besch = VerzamelVervolgtekst(regels, ref tmp, n, ma.Groups[2].Value.Trim(), true);
                    groep.Add(new Kop { Niveau = "akte", Titel = Inkorten(ma.Groups[1].Value + " - " + besch, maxTitel), Pagina = pg, Nummer = ma.Groups[1].Value, Regel = j });
                }
                else
                {
                    TitelRes b = LeesBerichtTitel(regels, j + 1, n, true);
                    string titel = b != null ? b.Titel : Regex.Replace(eerste, @"[.\s]+$", "");
                    groep.Add(new Kop { Niveau = "bericht", Titel = Inkorten(titel, maxTitel), Pagina = pg, Nummer = "", Regel = j });
                }
                nieuw.Add(groep);
            }
            if (nieuw.Count == 0) return;
            nieuw = nieuw.OrderBy(g => g[0].Pagina).ThenBy(g => g[0].Regel).ToList();

            // samenvoegen in documentvolgorde
            var uit = new List<Kop>();
            int gi = 0;
            Kop laatsteP1Dienst = null;
            bool vorigeUitPas2 = false;
            string laatsteDienstUit = null;
            Action<Kop> leeg = k =>
            {
                while (gi < nieuw.Count && (k == null || nieuw[gi][0].Pagina < k.Pagina
                       || (nieuw[gi][0].Pagina == k.Pagina && nieuw[gi][0].Regel < k.Regel)))
                {
                    foreach (Kop kop in nieuw[gi])
                    {
                        if (kop.Niveau == "dienst")
                        {
                            if (laatsteDienstUit != null && string.Equals(laatsteDienstUit, kop.Titel, StringComparison.OrdinalIgnoreCase)) continue;
                            laatsteDienstUit = kop.Titel;
                        }
                        uit.Add(kop);
                    }
                    vorigeUitPas2 = true;
                    gi++;
                }
            };
            foreach (Kop k in res.Koppen)
            {
                leeg(k);
                if (k.Niveau == "sectie") { laatsteP1Dienst = null; laatsteDienstUit = null; }
                if (k.Niveau == "dienst") { laatsteP1Dienst = k; laatsteDienstUit = k.Titel; }
                else if (vorigeUitPas2 && Rang[k.Niveau] > 1 && laatsteP1Dienst != null)
                {
                    // terug onder de vorige dienst
                    uit.Add(new Kop { Niveau = "dienst", Titel = laatsteP1Dienst.Titel, Pagina = k.Pagina, Nummer = "", Regel = k.Regel });
                    laatsteDienstUit = laatsteP1Dienst.Titel;
                }
                uit.Add(k);
                vorigeUitPas2 = false;
            }
            leeg(null);
            res.Koppen = uit;
        }

        // Voor elke kop de index van zijn bovenliggende kop (-1 = bovenaan), zoals build_bookmarks
        public static int[] OuderIndexen(List<Kop> koppen)
        {
            var ouders = new int[koppen.Count];
            var laatste = new int[AantalRangen];
            for (int k = 0; k < laatste.Length; k++) laatste[k] = -1;

            for (int h = 0; h < koppen.Count; h++)
            {
                int idx = Rang[koppen[h].Niveau];
                int ouder = -1;
                for (int e = idx - 1; e >= 0; e--)
                {
                    if (laatste[e] >= 0) { ouder = laatste[e]; break; }
                }
                ouders[h] = ouder;
                laatste[idx] = h;
                for (int v = idx + 1; v < AantalRangen; v++) laatste[v] = -1;
            }
            return ouders;
        }
    }

    // ---------------------------------------------------------------------------------
    //  Tekst uit de PDF lezen (regels per pagina)
    // ---------------------------------------------------------------------------------
    internal static class PdfTekst
    {
        private const int MinVerwachteTekens = 40;

        // Letters in de volgorde van de PDF zelf: nieuwe regel bij een andere basislijn of een
        // sprong naar links; spatie bij een zichtbare tussenruimte.
        private static List<string> LeesRegels(Pig.Content.Page page)
        {
            var regels = new List<string>();
            var sb = new StringBuilder();
            bool heeft = false;
            double pBasis = 0, pX0 = 0, pX1 = 0, pGr = 10;

            foreach (var l in page.Letters)
            {
                string v = l.Value ?? "";
                double gr = Convert.ToDouble(l.PointSize);
                if (gr <= 0) gr = 10.0;
                double x0 = Convert.ToDouble(l.StartBaseLine.X);
                double x1 = Convert.ToDouble(l.EndBaseLine.X);
                double y = Convert.ToDouble(l.StartBaseLine.Y);
                if (x1 < x0) { double tmp = x0; x0 = x1; x1 = tmp; }

                if (heeft)
                {
                    bool nieuweRegel = Math.Abs(y - pBasis) > 0.6 * Math.Max(gr, pGr)
                                       || x0 < pX0 - 0.5 * pGr;
                    if (nieuweRegel)
                    {
                        string klaar = sb.ToString().Trim();
                        if (klaar.Length > 0) regels.Add(klaar);
                        sb.Clear();
                    }
                    else if (v.Trim().Length > 0 && x0 - pX1 > 0.2 * pGr && sb.Length > 0 && sb[sb.Length - 1] != ' ')
                    {
                        sb.Append(' ');
                    }
                }

                sb.Append(v);
                pBasis = y; pX0 = x0; pX1 = x1; pGr = gr;
                heeft = true;
            }

            string laatste = sb.ToString().Trim();
            if (laatste.Length > 0) regels.Add(laatste);
            return regels;
        }

        public static Analyseresultaat Lees(string pad, int maxTitel, IProgress<Tuple<int, string>> voortgang, CancellationToken ct)
        {
            var res = new Analyseresultaat();
            var paginas = new List<List<string>>();

            using (var doc = Pig.PdfDocument.Open(pad))
            {
                int aantal = doc.NumberOfPages;
                res.AantalPaginas = aantal;
                for (int p = 1; p <= aantal; p++)
                {
                    ct.ThrowIfCancellationRequested();
                    List<string> regels;
                    try
                    {
                        regels = LeesRegels(doc.GetPage(p));
                    }
                    catch (Exception ex)
                    {
                        res.Waarschuwingen.Add("pagina " + p + ": fout bij lezen (" + ex.Message + ")");
                        regels = new List<string>();
                    }

                    int tekens = regels.Sum(r => r.Length);
                    if (tekens < MinVerwachteTekens)
                        res.Waarschuwingen.Add("pagina " + p + ": erg weinig tekst gevonden (" + tekens +
                            " tekens) - controleer deze pagina, mogelijk werden bladwijzers hier gemist.");

                    paginas.Add(regels);
                    if (voortgang != null)
                        voortgang.Report(Tuple.Create(Math.Min(80, p * 80 / aantal), "Pagina " + p + " van " + aantal + " gelezen"));
                }
            }

            if (voortgang != null) voortgang.Report(Tuple.Create(85, "Structuur wordt gezocht (Nederlandstalig gedeelte)..."));
            Structuur.ZoekKoppen(paginas, maxTitel, res);
            return res;
        }
    }

    // ---------------------------------------------------------------------------------
    //  Uitvoer: bladwijzers in de PDF schrijven
    // ---------------------------------------------------------------------------------
    internal static class Uitvoer
    {
        // Als het pad al bestaat: _1, _2, ... voor de extensie (zoals get_unique_path)
        public static string UniekePad(string pad)
        {
            if (!File.Exists(pad)) return pad;
            string map = Path.GetDirectoryName(pad);
            string naam = Path.GetFileNameWithoutExtension(pad);
            string ext = Path.GetExtension(pad);
            int teller = 1;
            while (true)
            {
                string nieuw = Path.Combine(map, naam + "_" + teller + ext);
                if (!File.Exists(nieuw)) return nieuw;
                teller++;
            }
        }

        public static Resultaat Schrijf(string invoer, string map, List<Kop> koppen,
            IProgress<Tuple<int, string>> voortgang, CancellationToken ct)
        {
            Directory.CreateDirectory(map);
            string basis = Path.GetFileNameWithoutExtension(invoer);
            string pad = UniekePad(Path.Combine(map, basis + "_bladwijzer.pdf"));

            ct.ThrowIfCancellationRequested();
            if (voortgang != null) voortgang.Report(Tuple.Create(90, "PDF wordt gekopieerd en bladwijzers worden opgebouwd..."));

            using (var pdf = new ITPdf.PdfDocument(new ITPdf.PdfReader(invoer), new ITPdf.PdfWriter(pad)))
            {
                // iText-vermelding voor de AGPL-versie. Laat de bestaande Producer-regel
                // ongemoeid: iText werkt de producer zelf bij bij het sluiten van de PDF.
                var info = pdf.GetDocumentInfo();
                info.SetMoreInfo("iTextCopyright", "Copyright (c) 1998-2026 Apryse Group NV");
                info.SetMoreInfo("iTextLicense", "GNU Affero General Public License v3 (AGPL-3.0) - https://www.gnu.org/licenses/agpl-3.0.html");

                // Bestaande bladwijzers van het origineel verwijderen
                pdf.GetCatalog().GetPdfObject().Remove(ITPdf.PdfName.Outlines);
                ITPdf.PdfOutline wortel = pdf.GetOutlines(false);

                int aantalPaginas = pdf.GetNumberOfPages();
                int[] ouders = Structuur.OuderIndexen(koppen);
                var items = new ITPdf.PdfOutline[koppen.Count];

                for (int h = 0; h < koppen.Count; h++)
                {
                    ct.ThrowIfCancellationRequested();
                    ITPdf.PdfOutline ouder = ouders[h] >= 0 ? items[ouders[h]] : wortel;
                    ITPdf.PdfOutline item = ouder.AddOutline(koppen[h].Titel);
                    int pagina = Math.Max(1, Math.Min(aantalPaginas, koppen[h].Pagina + 1));
                    item.AddDestination(ITNav.PdfExplicitDestination.CreateFit(pdf.GetPage(pagina)));
                    item.SetOpen(false);
                    items[h] = item;
                }
                pdf.GetCatalog().SetPageMode(ITPdf.PdfName.UseOutlines);
            }

            if (voortgang != null) voortgang.Report(Tuple.Create(100, "Klaar"));
            return new Resultaat { PdfPad = pad, PdfBytes = new FileInfo(pad).Length, Aantal = koppen.Count };
        }
    }

    // ---------------------------------------------------------------------------------
    //  Startscherm met belangrijke informatie (Enter om verder te gaan)
    // ---------------------------------------------------------------------------------
    internal sealed class StartScherm : Form
    {
        public StartScherm()
        {
            Text = "Bladwijzers Staatsblad - belangrijke informatie";
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            StartPosition = FormStartPosition.CenterScreen;
            ClientSize = new Size(680, 560);
            Font = new Font("Segoe UI", 10f);
            BackColor = Color.White;

            var kop = new Panel { Dock = DockStyle.Top, Height = 88, BackColor = Thema.Donker };
            kop.Controls.Add(new Label
            {
                Text = "Bladwijzers Staatsblad",
                ForeColor = Color.White,
                Font = new Font("Segoe UI Semibold", 20f),
                AutoSize = true,
                Location = new Point(22, 10)
            });
            kop.Controls.Add(new Label
            {
                Text = "Belgisch Staatsblad / wetteksten  -  versie " + Thema.Versie,
                ForeColor = Color.FromArgb(200, 215, 235),
                AutoSize = true,
                Location = new Point(26, 55)
            });

            var tekst = new Label
            {
                AutoSize = false,
                Location = new Point(24, 104),
                Size = new Size(632, 372),
                Text =
                    "Lees dit even voor u begint:\r\n\r\n" +
                    "•  Benodigdheden: het programma is volledig zelfstandig (alle onderdelen zitten erin). " +
                    "U hebt enkel nog een PDF-lezer nodig (bv. Adobe Acrobat of Reader) om de resultaten te bekijken.\r\n\r\n" +
                    "•  Gebruik is voor eigen verantwoordelijkheid. De herkenning van de structuur en van de taal is " +
                    "automatisch en kan fouten bevatten: controleer de bladwijzers steeds steekproefsgewijs.\r\n\r\n" +
                    "•  Installeer of gebruik het programma niet op een netwerk zonder toestemming van de netwerkbeheerder.\r\n\r\n" +
                    "•  Het programma is niet digitaal ondertekend: uw antivirus of Windows SmartScreen kan een waarschuwing geven. " +
                    "Controleer het bestand; negeer geen waarschuwingen en schakel geen beveiliging uit.\r\n\r\n" +
                    "•  De PDF-verwerking gebeurt lokaal op uw computer."
            };

            var ok = new Button
            {
                Text = "Doorgaan  (Enter)",
                DialogResult = DialogResult.OK,
                Size = new Size(190, 40),
                Location = new Point(466, 500),
                BackColor = Thema.Accent,
                ForeColor = Color.White,
                FlatStyle = FlatStyle.Flat
            };
            ok.FlatAppearance.BorderSize = 0;
            var nee = new Button
            {
                Text = "Afsluiten",
                DialogResult = DialogResult.Cancel,
                Size = new Size(120, 40),
                Location = new Point(332, 500)
            };

            Controls.Add(tekst);
            Controls.Add(ok);
            Controls.Add(nee);
            Controls.Add(kop);
            AcceptButton = ok;
            CancelButton = nee;
        }
    }

    // ---------------------------------------------------------------------------------
    //  Info-venster met klikbare links naar de broncode van de gebruikte bibliotheken
    // ---------------------------------------------------------------------------------
    internal sealed class InfoVenster : Form
    {
        public InfoVenster()
        {
            Text = "Info";
            StartPosition = FormStartPosition.CenterParent;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            ShowInTaskbar = false;
            ClientSize = new Size(560, 365);
            Font = new Font("Segoe UI", 9.5f);

            int y = 14;
            Controls.Add(new Label
            {
                Text = "Bladwijzers Staatsblad, versie " + Thema.Versie,
                Font = new Font("Segoe UI Semibold", 12f),
                AutoSize = true,
                Location = new Point(16, y)
            });
            y += 36;
            Controls.Add(new Label { Text = "Gebruikte bibliotheken:", AutoSize = true, Location = new Point(16, y) });
            y += 26;
            y = VoegRegelToe("\u2022 PdfPig (Apache-2.0) - tekst lezen. Broncode:", "https://github.com/UglyToad/PdfPig", y);
            y = VoegRegelToe("\u2022 iText (AGPL-3.0) - bladwijzers schrijven. Broncode:", "https://github.com/itext/itext-dotnet", y);
            y += 6;
            Controls.Add(new Label
            {
                Text = "Deze applicatie en iText worden onder AGPL-3.0 aangeboden, zonder garantie. " +
                       "Wie het programma verspreidt, moet de vereiste overeenkomstige broncode beschikbaar houden. " +
                       "Zie de licentie en de projectpagina voor broncode en voorwaarden.",
                Location = new Point(16, y),
                Size = new Size(528, 70)
            });
            y += 78;
            var lnk = new LinkLabel { Text = "https://www.gnu.org/licenses/agpl-3.0.html", AutoSize = true, Location = new Point(16, y) };
            lnk.LinkClicked += (s, e) => Open(lnk.Text);
            Controls.Add(lnk);

            var bron = new LinkLabel { Text = "Broncode StaatsbladBladwijzers op GitHub", AutoSize = true, Location = new Point(16, 286) };
            bron.LinkClicked += (s, e) => Open("https://github.com/jurinfo-eric/StaatsbladBladwijzers");
            Controls.Add(bron);

            var ok = new Button { Text = "Sluiten", Size = new Size(100, 30), Location = new Point(444, 321), DialogResult = DialogResult.OK };
            Controls.Add(ok);
            AcceptButton = ok;
            CancelButton = ok;
        }

        private int VoegRegelToe(string tekst, string url, int y)
        {
            Controls.Add(new Label { Text = tekst, AutoSize = true, Location = new Point(28, y) });
            y += 22;
            var lnk = new LinkLabel { Text = url, AutoSize = true, Location = new Point(44, y) };
            lnk.LinkClicked += (s, e) => Open(url);
            Controls.Add(lnk);
            return y + 28;
        }

        private static void Open(string url)
        {
            try { Process.Start(new ProcessStartInfo(url) { UseShellExecute = true }); }
            catch { /* geen standaardbrowser beschikbaar */ }
        }
    }

    // ---------------------------------------------------------------------------------
    //  Hoofdvenster
    // ---------------------------------------------------------------------------------
    internal sealed class HoofdVenster : Form
    {
        private TextBox txtInvoer, txtUitvoer;
        private CheckBox chkZelfdeMap, chkOpenMap;
        private NumericUpDown numTitel;
        private Button btnInvoer, btnUitvoer, btnAnalyse, btnStart, btnAnnuleer;
        private ProgressBar balk;
        private Label lblStatus, lblTelling;
        private TabControl tabs;
        private TabPage tabStructuur, tabResultaat, tabLog;
        private TreeView boom;
        private ListView lijst;
        private RichTextBox log;

        private Analyseresultaat analyse;
        private CancellationTokenSource cts;

        public HoofdVenster()
        {
            Text = "Bladwijzers - Belgisch Staatsblad / wetteksten";
            Font = new Font("Segoe UI", 9.5f);
            StartPosition = FormStartPosition.CenterScreen;
            ClientSize = new Size(1040, 760);
            MinimumSize = new Size(900, 640);
            BackColor = Color.White;
            AllowDrop = true;
            DragEnter += (s, e) =>
            {
                if (e.Data != null && e.Data.GetDataPresent(DataFormats.FileDrop)) e.Effect = DragDropEffects.Copy;
            };
            DragDrop += (s, e) =>
            {
                var bestanden = e.Data.GetData(DataFormats.FileDrop) as string[];
                if (bestanden != null && bestanden.Length > 0) StelInvoerIn(bestanden[0]);
            };
            BouwScherm();
            Log("Programma gestart. Kies een PDF (of sleep ze in dit venster).");
        }

        // ------------------------------ scherm opbouwen ------------------------------
        private Button MaakKnop(string tekst, int breedte, bool primair)
        {
            var b = new Button
            {
                Text = tekst,
                Size = new Size(breedte, 34),
                FlatStyle = FlatStyle.Flat,
                Margin = new Padding(0, 0, 8, 0),
                Cursor = Cursors.Hand
            };
            if (primair)
            {
                b.BackColor = Thema.Accent;
                b.ForeColor = Color.White;
                b.FlatAppearance.BorderSize = 0;
                b.Font = new Font("Segoe UI Semibold", 9.5f);
            }
            else
            {
                b.BackColor = Color.White;
                b.FlatAppearance.BorderColor = Color.FromArgb(170, 180, 195);
            }
            return b;
        }

        private GroupBox MaakGroep(string titel)
        {
            return new GroupBox
            {
                Text = titel,
                Dock = DockStyle.Top,
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                Padding = new Padding(10, 6, 10, 10),
                Margin = new Padding(0, 0, 0, 8)
            };
        }

        private TableLayoutPanel MaakRij(TextBox tb, Button knop)
        {
            var t = new TableLayoutPanel
            {
                Dock = DockStyle.Top,
                AutoSize = true,
                ColumnCount = 2,
                RowCount = 1
            };
            t.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
            t.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 130f));
            tb.Dock = DockStyle.Fill;
            tb.Margin = new Padding(0, 5, 8, 0);
            knop.Dock = DockStyle.Fill;
            knop.Margin = new Padding(0);
            t.Controls.Add(tb, 0, 0);
            t.Controls.Add(knop, 1, 0);
            return t;
        }

        private void BouwScherm()
        {
            // Kop
            var kop = new Panel { Dock = DockStyle.Top, Height = 74, BackColor = Thema.Donker };
            kop.Controls.Add(new Label
            {
                Text = "Bladwijzers Staatsblad",
                ForeColor = Color.White,
                Font = new Font("Segoe UI Semibold", 18f),
                AutoSize = true,
                Location = new Point(18, 8)
            });
            kop.Controls.Add(new Label
            {
                Text = "Geneste bladwijzers (Overheidsdienst, wet/besluit, Boek, Titel, Hoofdstuk, Afdeling, Artikel), Nederlandstalig gedeelte",
                ForeColor = Color.FromArgb(200, 215, 235),
                AutoSize = true,
                Location = new Point(21, 46)
            });
            var btnInfo = new Button
            {
                Text = "Info",
                Size = new Size(70, 30),
                Location = new Point(900, 22),
                FlatStyle = FlatStyle.Flat,
                ForeColor = Color.White
            };
            btnInfo.FlatAppearance.BorderColor = Color.FromArgb(200, 215, 235);
            btnInfo.Click += (s, e) => { using (var f = new InfoVenster()) f.ShowDialog(this); };
            kop.Controls.Add(btnInfo);
            kop.Resize += (s, e) => { btnInfo.Left = kop.Width - btnInfo.Width - 20; };

            // Invoer
            txtInvoer = new TextBox();
            btnInvoer = MaakKnop("Bladeren...", 120, false);
            btnInvoer.Click += (s, e) => KiesInvoer();
            var gInvoer = MaakGroep("1.  Invoerbestand (PDF)");
            gInvoer.Controls.Add(MaakRij(txtInvoer, btnInvoer));

            // Uitvoer
            txtUitvoer = new TextBox { Enabled = false };
            btnUitvoer = MaakKnop("Bladeren...", 120, false);
            btnUitvoer.Enabled = false;
            btnUitvoer.Click += (s, e) => KiesUitvoer();
            chkZelfdeMap = new CheckBox { Text = "Opslaan in dezelfde map als het invoerbestand (naam: ..._bladwijzer.pdf)", Checked = true, AutoSize = true, Dock = DockStyle.Top, Margin = new Padding(0, 6, 0, 0) };
            chkZelfdeMap.CheckedChanged += (s, e) =>
            {
                txtUitvoer.Enabled = !chkZelfdeMap.Checked;
                btnUitvoer.Enabled = !chkZelfdeMap.Checked;
            };
            var gUitvoer = MaakGroep("2.  Opslagmap");
            gUitvoer.Controls.Add(MaakRij(txtUitvoer, btnUitvoer));
            gUitvoer.Controls.Add(chkZelfdeMap);

            // Opties
            chkOpenMap = new CheckBox { Text = "Map openen na afloop", Checked = true, AutoSize = true, Margin = new Padding(0, 4, 18, 4) };
            var lblTitel = new Label { Text = "Max. lengte bladwijzer:", AutoSize = true, Margin = new Padding(0, 8, 4, 0) };
            numTitel = new NumericUpDown { Minimum = 40, Maximum = 1000, Value = 256, Width = 65, Margin = new Padding(0, 4, 0, 0) };
            var lblNota = new Label { Text = "   Enkel het Nederlandstalige gedeelte krijgt bladwijzers.", AutoSize = true, ForeColor = Color.DimGray, Margin = new Padding(10, 8, 0, 0) };
            var vlOpties = new FlowLayoutPanel { Dock = DockStyle.Top, AutoSize = true, WrapContents = true };
            vlOpties.Controls.AddRange(new Control[] { chkOpenMap, lblTitel, numTitel, lblNota });
            var gOpties = MaakGroep("3.  Opties");
            gOpties.Controls.Add(vlOpties);

            // Knoppen
            btnAnalyse = MaakKnop("Enkel analyseren", 150, false);
            btnStart = MaakKnop("Bladwijzers aanmaken", 200, true);
            btnAnnuleer = MaakKnop("Annuleren", 110, false);
            btnAnnuleer.Enabled = false;
            btnAnalyse.Click += async (s, e) => await Uitvoeren(false);
            btnStart.Click += async (s, e) => await Uitvoeren(true);
            btnAnnuleer.Click += (s, e) => { if (cts != null) cts.Cancel(); };
            var vlKnoppen = new FlowLayoutPanel { Dock = DockStyle.Top, AutoSize = true, Margin = new Padding(0, 0, 0, 6) };
            vlKnoppen.Controls.AddRange(new Control[] { btnStart, btnAnalyse, btnAnnuleer });

            // Voortgang
            balk = new ProgressBar { Dock = DockStyle.Top, Height = 16, Style = ProgressBarStyle.Continuous };
            lblStatus = new Label { Dock = DockStyle.Top, Height = 24, Text = "Klaar om te starten.", TextAlign = ContentAlignment.MiddleLeft };
            var pnlVoortgang = new Panel { Dock = DockStyle.Top, Height = 44, Margin = new Padding(0, 0, 0, 6) };
            pnlVoortgang.Controls.Add(lblStatus);
            pnlVoortgang.Controls.Add(balk);

            // Tabbladen
            tabs = new TabControl { Dock = DockStyle.Fill };
            tabStructuur = new TabPage("Gevonden structuur");
            tabResultaat = new TabPage("Aangemaakte bestanden");
            tabLog = new TabPage("Logboek");
            tabs.TabPages.AddRange(new[] { tabStructuur, tabResultaat, tabLog });

            // Tab structuur
            boom = new TreeView { Dock = DockStyle.Fill, BorderStyle = BorderStyle.None, ShowLines = true, HideSelection = false };
            lblTelling = new Label { Dock = DockStyle.Top, Height = 26, Text = "Nog niet geanalyseerd.", TextAlign = ContentAlignment.MiddleLeft, Padding = new Padding(4, 0, 0, 0) };
            tabStructuur.Controls.Add(boom);
            tabStructuur.Controls.Add(lblTelling);

            // Tab resultaat
            lijst = new ListView
            {
                Dock = DockStyle.Fill,
                View = View.Details,
                FullRowSelect = true,
                GridLines = true,
                HideSelection = false
            };
            lijst.Columns.Add("Soort", 230);
            lijst.Columns.Add("Bestand", 350);
            lijst.Columns.Add("Grootte (bytes)", 130);
            lijst.Columns.Add("Opmerking", 280);
            lijst.DoubleClick += (s, e) => OpenGeselecteerd();
            var menu = new ContextMenuStrip();
            menu.Items.Add("Openen", null, (s, e) => OpenGeselecteerd());
            menu.Items.Add("Tonen in map", null, (s, e) => ToonInMap());
            lijst.ContextMenuStrip = menu;
            var lblHint = new Label { Dock = DockStyle.Bottom, Height = 24, Text = "Dubbelklik om het bestand te openen; rechtermuisknop voor meer keuzes.", ForeColor = Color.DimGray };
            tabResultaat.Controls.Add(lijst);
            tabResultaat.Controls.Add(lblHint);

            // Tab logboek
            log = new RichTextBox { Dock = DockStyle.Fill, ReadOnly = true, BackColor = Color.White, BorderStyle = BorderStyle.None, Font = new Font("Consolas", 9.5f) };
            tabLog.Controls.Add(log);

            // Alles samenvoegen
            var stapel = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 6, Padding = new Padding(14, 12, 14, 8) };
            stapel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
            for (int i = 0; i < 5; i++) stapel.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            stapel.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));
            gInvoer.Dock = DockStyle.Fill; gUitvoer.Dock = DockStyle.Fill; gOpties.Dock = DockStyle.Fill;
            vlKnoppen.Dock = DockStyle.Fill; pnlVoortgang.Dock = DockStyle.Fill;
            stapel.Controls.Add(gInvoer, 0, 0);
            stapel.Controls.Add(gUitvoer, 0, 1);
            stapel.Controls.Add(gOpties, 0, 2);
            stapel.Controls.Add(vlKnoppen, 0, 3);
            stapel.Controls.Add(pnlVoortgang, 0, 4);
            stapel.Controls.Add(tabs, 0, 5);

            Controls.Add(stapel);
            Controls.Add(kop);
        }

        // ------------------------------ hulpfuncties ------------------------------
        private void Log(string tekst)
        {
            log.AppendText(DateTime.Now.ToString("HH:mm:ss") + "  " + tekst + "\r\n");
            log.SelectionStart = log.TextLength;
            log.ScrollToCaret();
        }

        private void StelInvoerIn(string pad)
        {
            if (!pad.EndsWith(".pdf", StringComparison.OrdinalIgnoreCase))
            {
                MessageBox.Show(this, "Dit is geen PDF-bestand.", "Ongeldig bestand", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }
            txtInvoer.Text = pad;
            analyse = null;
            boom.Nodes.Clear();
            lblTelling.Text = "Nog niet geanalyseerd.";
            Log("Invoerbestand gekozen: " + pad);
        }

        private void KiesInvoer()
        {
            using (var dlg = new OpenFileDialog())
            {
                dlg.Title = "Kies een PDF-bestand";
                dlg.Filter = "PDF-bestanden (*.pdf)|*.pdf|Alle bestanden (*.*)|*.*";
                if (File.Exists(txtInvoer.Text)) dlg.InitialDirectory = Path.GetDirectoryName(txtInvoer.Text);
                if (dlg.ShowDialog(this) == DialogResult.OK) StelInvoerIn(dlg.FileName);
            }
        }

        private void KiesUitvoer()
        {
            using (var dlg = new FolderBrowserDialog())
            {
                dlg.Description = "Selecteer de map waarin het bestand met bladwijzers bewaard moet worden";
                dlg.UseDescriptionForTitle = true;
                if (Directory.Exists(txtUitvoer.Text)) dlg.SelectedPath = txtUitvoer.Text;
                if (dlg.ShowDialog(this) == DialogResult.OK) txtUitvoer.Text = dlg.SelectedPath;
            }
        }

        private void ZetBezig(bool bezig)
        {
            btnStart.Enabled = !bezig;
            btnAnalyse.Enabled = !bezig;
            btnInvoer.Enabled = !bezig;
            btnUitvoer.Enabled = !bezig && !chkZelfdeMap.Checked;
            btnAnnuleer.Enabled = bezig;
            UseWaitCursor = bezig;
        }

        private static string Bytes(long n)
        {
            return n.ToString("N0", new CultureInfo("nl-BE"));
        }

        // De gevonden structuur als boom tonen (zoals het bladwijzerpaneel)
        private void VulBoom()
        {
            boom.BeginUpdate();
            boom.Nodes.Clear();
            if (analyse != null)
            {
                var koppen = analyse.Koppen;
                int[] ouders = Structuur.OuderIndexen(koppen);
                var knopen = new TreeNode[koppen.Count];
                for (int h = 0; h < koppen.Count; h++)
                {
                    var knoop = new TreeNode(koppen[h].Titel + "    (p. " + (koppen[h].Pagina + 1) + ")");
                    knopen[h] = knoop;
                    if (ouders[h] >= 0) knopen[ouders[h]].Nodes.Add(knoop);
                    else boom.Nodes.Add(knoop);
                }
                // Alleen de bovenste niveaus openklappen
                foreach (TreeNode n in boom.Nodes) n.Expand();

                var telling = koppen.GroupBy(k => k.Niveau).ToDictionary(g => g.Key, g => g.Count());
                var delen = new List<string>();
                foreach (string niveau in Structuur.Hierarchie)
                    if (telling.ContainsKey(niveau)) delen.Add(niveau + ": " + telling[niveau]);
                lblTelling.Text = koppen.Count + " bladwijzer(s) gevonden" + (delen.Count > 0 ? "  (" + string.Join(", ", delen) + ")" : "");
            }
            boom.EndUpdate();
        }

        private string GeselecteerdPad()
        {
            if (lijst.SelectedItems.Count == 0) return null;
            return lijst.SelectedItems[0].Tag as string;
        }

        private void OpenGeselecteerd()
        {
            string pad = GeselecteerdPad();
            if (string.IsNullOrEmpty(pad) || !File.Exists(pad)) return;
            try { Process.Start(new ProcessStartInfo(pad) { UseShellExecute = true }); }
            catch (Exception ex) { MessageBox.Show(this, ex.Message, "Openen mislukt", MessageBoxButtons.OK, MessageBoxIcon.Warning); }
        }

        private void ToonInMap()
        {
            string pad = GeselecteerdPad();
            if (string.IsNullOrEmpty(pad) || !File.Exists(pad)) return;
            try { Process.Start(new ProcessStartInfo("explorer.exe", "/select,\"" + pad + "\"") { UseShellExecute = true }); }
            catch (Exception ex) { Log("Map openen mislukt: " + ex.Message); }
        }

        // ------------------------------ hoofdverwerking ------------------------------
        private async Task Uitvoeren(bool schrijven)
        {
            string pad = txtInvoer.Text.Trim().Trim('"');
            if (!File.Exists(pad))
            {
                MessageBox.Show(this, "Kies eerst een bestaand PDF-bestand.", "Geen invoerbestand", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            string map = chkZelfdeMap.Checked || txtUitvoer.Text.Trim().Length == 0
                ? Path.GetDirectoryName(pad)
                : txtUitvoer.Text.Trim().Trim('"');
            int maxTitel = (int)numTitel.Value;

            cts = new CancellationTokenSource();
            CancellationToken token = cts.Token;
            var voortgang = new Progress<Tuple<int, string>>(t =>
            {
                balk.Value = Math.Max(0, Math.Min(100, t.Item1));
                lblStatus.Text = t.Item2;
            });

            ZetBezig(true);
            balk.Value = 0;
            lblStatus.Text = "PDF wordt gelezen...";
            Log("Analyse gestart: " + Path.GetFileName(pad));

            try
            {
                analyse = await Task.Run(() => PdfTekst.Lees(pad, maxTitel, voortgang, token), token);
                VulBoom();
                tabs.SelectedTab = tabStructuur;

                Log("Analyse klaar: " + analyse.AantalPaginas + " pagina's, " + analyse.Koppen.Count + " bladwijzer(s) gevonden.");
                Log("Taalwissels (instantienamen): " + analyse.TaalWissels + "; overgeslagen wegens andere taal dan Nederlands: " + analyse.OvergeslagenTaal);
                if (analyse.Waarschuwingen.Count > 0)
                {
                    Log(analyse.Waarschuwingen.Count + " waarschuwing(en) bij het lezen van de tekst:");
                    foreach (var w in analyse.Waarschuwingen.Take(50)) Log("  - " + w);
                    if (analyse.Waarschuwingen.Count > 50) Log("  ... en nog " + (analyse.Waarschuwingen.Count - 50) + " andere.");
                }

                if (!schrijven)
                {
                    balk.Value = 100;
                    lblStatus.Text = "Analyse klaar: " + analyse.Koppen.Count + " bladwijzer(s) gevonden.";
                    return;
                }

                if (analyse.Koppen.Count == 0)
                {
                    var antwoord = MessageBox.Show(this,
                        "Er werden geen wets-/besluitsopschriften, titels, boeken, hoofdstukken, afdelingen, " +
                        "onderafdelingen of artikelen gevonden in het Nederlandstalige gedeelte van dit document.\r\n\r\n" +
                        "Wil je toch een kopie opslaan (zonder bladwijzers)?",
                        "Geen structuur gevonden", MessageBoxButtons.YesNo, MessageBoxIcon.Question);
                    if (antwoord != DialogResult.Yes)
                    {
                        lblStatus.Text = "Afgebroken: geen structuur gevonden.";
                        Log("Afgebroken: geen structuur gevonden.");
                        return;
                    }
                }

                var koppen = analyse.Koppen;
                Resultaat r = await Task.Run(() => Uitvoer.Schrijf(pad, map, koppen, voortgang, token), token);

                lijst.Items.Clear();
                var li = new ListViewItem(new[]
                {
                    "PDF met bladwijzers",
                    Path.GetFileName(r.PdfPad),
                    Bytes(r.PdfBytes),
                    r.Aantal + " bladwijzer(s)"
                });
                li.Tag = r.PdfPad;
                lijst.Items.Add(li);
                Log("PDF: " + r.PdfPad + " (" + Bytes(r.PdfBytes) + " bytes)");

                tabs.SelectedTab = tabResultaat;
                lblStatus.Text = r.Aantal + " bladwijzer(s) aangemaakt in " + map;

                string melding = r.Aantal + " bladwijzer(s) aangemaakt.\r\n\r\nBestand opgeslagen als:\r\n" + r.PdfPad;
                if (analyse.Waarschuwingen.Count > 0)
                    melding += "\r\n\r\nLet op: " + analyse.Waarschuwingen.Count + " pagina(s) gaven weinig tekst (zie het logboek). Daar kunnen bladwijzers ontbreken.";
                MessageBox.Show(this, melding, "Klaar", MessageBoxButtons.OK, MessageBoxIcon.Information);

                if (chkOpenMap.Checked)
                {
                    try
                    {
                        Process.Start(new ProcessStartInfo("explorer.exe", "\"" + map + "\"") { UseShellExecute = true });
                    }
                    catch (Exception exMap)
                    {
                        Log("De map kon niet automatisch geopend worden: " + exMap.Message);
                    }
                }
            }
            catch (OperationCanceledException)
            {
                lblStatus.Text = "Geannuleerd.";
                Log("Verwerking geannuleerd door de gebruiker.");
            }
            catch (Exception ex)
            {
                lblStatus.Text = "Fout tijdens het verwerken.";
                Log("FOUT: " + ex);
                MessageBox.Show(this, "Er is een fout opgetreden tijdens het verwerken van de PDF:\r\n\r\n" + ex.Message,
                    "Fout", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
            finally
            {
                ZetBezig(false);
                if (cts != null) { cts.Dispose(); cts = null; }
            }
        }
    }
}
