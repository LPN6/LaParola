using AvalonDock.Layout;
using System.Collections.ObjectModel;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using System.Xml;

namespace LaParola.Utilities
{
    partial class Funzioni
    {
        internal static string AggiungiZero(string stringa, int lunghezza)
        {
            return stringa?.PadLeft(lunghezza, '0') ?? new string('0', lunghezza);
        }

        internal static string AggiungiZero(int numero, int lunghezza)
        {
            return AggiungiZero(numero.ToString(CultureInfo.InvariantCulture), lunghezza);
        }

        public static string[] SplitString(string stringa, char divisore)
        {
            return SplitString(stringa, [divisore]);
        }

        public static string[] SplitString(string stringa, char[] divisore)
        {
            return stringa.Split(divisore, StringSplitOptions.RemoveEmptyEntries);
        }

        public static bool IsLettera(char c)
        {
            return (Char.IsLetter(c) || Char.GetUnicodeCategory(c) == UnicodeCategory.NonSpacingMark || (c >= '\u02be' && c <= '\u02bf')); // gli ultimi caratteri sono usati nella traslitterazione dell'ebraico
        }

        public static bool IsLetteraONumero(char c)
        {
            return (Char.IsLetterOrDigit(c) || Char.GetUnicodeCategory(c) == UnicodeCategory.OtherNumber || Char.GetUnicodeCategory(c) == UnicodeCategory.NonSpacingMark || (c >= '\u02be' && c <= '\u02bf'));
        }

        public static bool IsLetteraEbraica(char c)
        {
            return ((c >= '\u0591' && c <= '\u05f4') || (c >= '\ufb1e' && c <= '\ufb4f'));
        }

        public static bool IsLetteraGreca(char c)
        {
            return ((c >= '\u0370' && c <= '\u03ff') || (c >= '\u1f00' && c <= '\u1fff'));
        }

        /// <summary>
        /// Data una stringa con diverse lingue separate da una riga verticale |, restituisce la prima
        /// </summary>
        /// <param name="lingua">Un elenco di lingue separate da una riga verticale.</param>
        /// <returns>La lingua principale.</returns>
        public static string LinguaPrincipale(string lingua)
        {
            if (!string.IsNullOrEmpty(lingua))
            {
                return SplitString(lingua, '|')[0].ToLower(CultureInfo.InvariantCulture);
            }
            else
            {
                return "";
            }
        }

        internal static string InnerTextInLingua(XmlNode nodoGenitore, string tag, string linguaInterfaccia)
        {
            string testoInLingua = string.Empty;
            XmlNodeList? sottoNodi = nodoGenitore.SelectNodes(tag);

            if (sottoNodi == null)
                return testoInLingua;

            foreach (XmlNode? sottoNodo in sottoNodi)
            {
                if (sottoNodo == null)
                    continue;

                // Cache the attribute in a local variable to satisfy the nullable flow analyzer
                XmlAttribute? langAttr = sottoNodo.Attributes?["language"];
                if (langAttr == null)
                {
                    if (string.IsNullOrEmpty(testoInLingua))
                    {
                        testoInLingua = sottoNodo.InnerText;
                    }
                }
                else if (langAttr.Value == linguaInterfaccia)
                {
                    testoInLingua = sottoNodo.InnerText;
                }
            }

            return testoInLingua;
        }

        public static bool RightToLeft(string lingua)
        {
            string linguaPrincipale = LinguaPrincipale(lingua);
            return (linguaPrincipale == "he" || linguaPrincipale == "ar");
        }

        public static string ConvertiUnicodeInRtf(string rtf)
        {
            if (string.IsNullOrEmpty(rtf))
                return string.Empty;

            StringBuilder sb = new(rtf.Length + 256);

            foreach (char c in rtf)
            {
                if (c < 128)
                {
                    sb.Append(c);
                }
                else
                {
                    // RTF requires a signed 16-bit integer (-32768 to 32767)
                    // .Append((short)c) formats directly into StringBuilder without allocations
                    sb.Append(@"\u").Append((short)c).Append('?');
                }
            }

            return sb.ToString();
        }

        internal static void RtfInRtb(RichTextBox rtb, string testoRtf)
        {
            // Clear the empty paragraph entirely before loading the RTF blocks
            rtb.Document.Blocks.Clear();
            testoRtf = ConvertiUnicodeInRtf(MainWindow.AncoraRegEx.Replace(testoRtf, ""));

            if (!string.IsNullOrEmpty(testoRtf))
            {
                try
                {
                    TextRange range = new(rtb.Document.ContentStart, rtb.Document.ContentEnd);
                    using MemoryStream ms = new(Encoding.UTF8.GetBytes(testoRtf));
                    range.Load(ms, DataFormats.Rtf);

                    if (Services.ThemeManager.IsDark(MainWindow.settings.ThemeMode))
                    {
                        Brush fg = (Brush)Application.Current.FindResource("AppForegroundBrush");
                        range.ApplyPropertyValue(TextElement.ForegroundProperty, RtfColorTransformer.GetDarkThemedBrush(fg, Brushes.White));
                    }
                }
                catch //(Exception rtfEx)
                {
                    //Debug.WriteLine($"RTF Parsing failed: {rtfEx.Message}");

                    // Fallback: Display as plain text if it fails to parse
                    rtb.Document.Blocks.Clear();
                    rtb.Document.Blocks.Add(new Paragraph(new Run("")));
                }
            }
            else
            {
                rtb.Document.Blocks.Add(new Paragraph(new Run("")));
                rtb.Focus();
            }
        }

        public static List<string> ConvertiLink(List<string> stringheRtf, VersioneInformazioni info)
        {
            List<string> outStringhe = [];

            foreach (string rtfString in stringheRtf)
            {
                outStringhe.Add(ConvertiLink(rtfString, info));
            }
            return outStringhe;
        }

        public static string ConvertiLink(string stringaRtf, VersioneInformazioni info)
        {
            if (string.IsNullOrEmpty(stringaRtf)) return "";

            bool aggiungicf0 = stringaRtf.Contains("colortbl ;");

            // Pattern matches: \v \'02\v0 [Anchor] \v \'03 [\'05|\'06|\'07] [Data] \'04\v0 [optional trailing delimiter space]
            // Note: In verbatim strings (@""), the .NET Regex engine natively interprets \uXXXX escape codes.
            //string linkPattern = @"\\v\s*(?:\u0002|\\'02)\\v0\s*(?<anchor>.*?)\\v\s*(?:\u0003|\\'03)(?<type>[\u0005\u0006\u0007]|\\'0[567])(?<data>.*?)(?:\u0004|\\'04)\\v0\s?";
            // string linkpattern = @"\\v\s*(?:\\f\d+\s*)*(?:\u0002|\\'02)\\v0\s*(?<anchor>.*?)\\v\s*(?:\u0003|\\'03)(?<type>[\u0005\u0006\u0007]|\\'0[567])(?<data>.*?)(?:\u0004|\\'04)(?:\\cf\d+\s*)*\\v0\s?";
            Regex linkRegex = RegExConvertiIperlink();

            // Translate the old custom markers into standard RTF fields on the fly
            string processedRtf = linkRegex.Replace(stringaRtf, m =>
            {
                string anchor = m.Groups["anchor"].Value;

                // Normalize RTF hex escapes (e.g., "\'05") back to standard string representation if needed
                string type = m.Groups["type"].Value;
                if (type == "\\'05") type = "\u0005";
                else if (type == "\\'06") type = "\u0006";
                else if (type == "\\'07") type = "\u0007";

                string data = m.Groups["data"].Value;

                // Convertiamo le doppie barre dell'RTF in una singola barra pulita C#
                data = data.Replace(@"\\", @"\");
                // Convertiamo gli escape esadecimali RTF (es. \'f9 -> ù) nei rispettivi caratteri.
                data = RegexRtf().Replace(data, match =>
                {
                    byte b = Convert.ToByte(match.Groups[1].Value, 16);
                    // Encoding.Latin1 gestisce perfettamente lettere accentate occidentali (à, è, é, ì, ò, ù)
                    return Encoding.Latin1.GetString([b]);
                });
                // Convert literal RTF '\u1234?' sequences into actual C# Unicode characters
                data = RegexConvertiUnicodeCaratteri().Replace(data, match =>
                {
                    int code = int.Parse(match.Groups[1].Value);
                    return ((char)code).ToString();
                });

                // Map the internal type byte to the URI schemes
                string scheme = type switch
                {
                    "\u0005" => "bibbia:",
                    "\u0006" => "nota:",
                    "\u0007" => "filenome:",
                    _ => ""
                };

                if (!data.Contains('\\'))
                {
                    if (scheme == "bibbia:" && info.VersioneDelleNote.Length > 0)
                    {
                        data = info.VersioneDelleNote + @"\" + data;
                    }
                    else if (scheme == "nota:" || scheme == "filenome:")
                    {
                        data = info.Nome + @"\" + data;
                    }
                }

                // URL-encode the data payload to make it 100% safe for the WPF RTF Parser
                data = Uri.EscapeDataString(data);

                // Construct standard RTF hyperlink field code
                // aggiungere cf0 affinché il colore del link in RTF non cancelli il colore del setter in RichTextBoxEx
                if (aggiungicf0)
                    return $"{{\\field{{\\*\\fldinst HYPERLINK \"{scheme}{data}\"}}{{\\fldrslt {{\\cf0 {anchor}}}}}}}";
                else
                    return $"{{\\field{{\\*\\fldinst HYPERLINK \"{scheme}{data}\"}}{{\\fldrslt {anchor}}}}}";
            });

            return processedRtf;
        }

        [GeneratedRegex(@"\\u(-?\d+)\??")]
        private static partial Regex RegexConvertiUnicodeCaratteri();
        [GeneratedRegex(@"\\'([0-9a-fA-F]{2})")]
        private static partial Regex RegexRtf();
        [GeneratedRegex(@"\\v\s*(?:\\f\d+\s*)*(?:\u0002|\\'02)\\v0\s*(?<anchor>.*?)\\v\s*(?:\u0003|\\'03)(?<type>[\u0005\u0006\u0007]|\\'0[567])(?<data>.*?)(?:\u0004|\\'04)(?:\\cf\d+\s*)*\\v0\s?", RegexOptions.Compiled)]
        private static partial Regex RegExConvertiIperlink();


        public static List<LayoutDocument>? ListViewerDocuments()
        {
            if (Application.Current.MainWindow is MainWindow mw)
            {
                if (mw.FindName("Dock") is AvalonDock.DockingManager dock)
                {
                    LayoutRoot? root = dock.Layout;
                    if (root != null)
                    {
                        List<LayoutDocument> viewers = [.. root.Descendents()
                          .OfType<LayoutDocument>()
                          .Where(d => (d.ContentId ?? "").StartsWith("doc.viewer."))];
                        return viewers;
                    }
                }
            }
            return null;
        }

        #region ApriBrowser

        /// <summary>
        /// Apre un indirizzo Internet nel browser predefinito.
        /// </summary>
        /// <param name="url">L'indirizzo da aprire.</param>
        /// <param name="throwException">Se un eventuale errore è passato a chi ha chiamato questa routine, oppure è ignorato.</param>
        internal static void AprilFileOUrl(Uri url, bool throwException)
        {
            if (url == null)
                throw new ArgumentNullException(nameof(url));
            else
                AprilFileOUrl(url.ToString(), "", throwException);
        }

        /// <summary>
        /// Apre un indirizzo Internet nel browser predefinito.
        /// </summary>
        /// <param name="url">L'indirizzo da aprire.</param>
        /// <param name="throwException">Se un eventuale errore è passato a chi ha chiamato questa routine, oppure è ignorato.</param>
        internal static void AprilFileOUrl(string url, bool throwException)
        {
            AprilFileOUrl(url, "", throwException);
        }

        /// <summary>
        /// Apre un indirizzo Internet nel browser predefinito.
        /// </summary>
        /// <param name="url">L'indirizzo da aprire.</param>
        /// <param name="parametri">Gli eventuali parametri dell'indirizzo.</param>
        /// <param name="throwException">Se un eventuale errore è passato a chi ha chiamato questa routine, oppure è ignorato.</param>
        internal static void AprilFileOUrl(Uri url, string parametri, bool throwException)
        {
            if (url == null)
                throw new ArgumentNullException(nameof(url));
            else
                AprilFileOUrl(url.ToString(), parametri, throwException);
        }

        /// <summary>
        /// Apre un indirizzo Internet nel browser predefinito.
        /// </summary>
        /// <param name="url">L'indirizzo da aprire.</param>
        /// <param name="parametri">Gli eventuali parametri dell'indirizzo.</param>
        /// <param name="throwException">Se un eventuale errore è passato a chi ha chiamato questa routine, oppure è ignorato.</param>
        internal static void AprilFileOUrl(string url, string parametri, bool throwException)
        {
            if (string.IsNullOrWhiteSpace(url)) return;

            // 1. Salva l'eventuale cursore override attualmente attivo in WPF
            Cursor cursoreAttuale = Mouse.OverrideCursor;

            try
            {
                // 2. Imposta il cursore di attesa nativo di WPF a livello di applicazione
                Mouse.OverrideCursor = Cursors.AppStarting;

                // 3. Configura ProcessStartInfo (Obbligatorio per i link web in .NET moderno)
                ProcessStartInfo psi = new()
                {
                    FileName = url,
                    Arguments = parametri ?? string.Empty,
                    UseShellExecute = true // Permette a Windows di capire che è un URL e aprire il browser
                };

                Process.Start(psi);
            }
            catch (Exception)
            {
                if (throwException)
                    throw;
            }
            finally
            {
                // 4. Ripristina il cursore precedente (senza chiamare Dispose(), ci pensa WPF)
                Mouse.OverrideCursor = cursoreAttuale;
            }
        }
        #endregion

        internal static string DizionarioDiVersione(string versione)
        {
            string dizionario = "";
            string lingua = MainWindow.Testi.Info(versione).Lingua.ToLowerInvariant();
            if (lingua.Length > 2)
                lingua = lingua[..2];
            switch (lingua)
            {
                case "it":
                    dizionario = MainWindow.settings.DizionarioItaliano;
                    break;
                case "en":
                    dizionario = MainWindow.settings.DizionarioInglese;
                    break;
                //                case "es":
                //                   dizionario = MainWindow.settings.DizionarioSpagnolo;
                //                  break;
                case "el":
                    dizionario = MainWindow.settings.DizionarioGreco;
                    break;
                case "he":
                case "he-t":
                    dizionario = MainWindow.settings.DizionarioEbraico;
                    break;
                case "la":
                    dizionario = MainWindow.settings.DizionarioLatino;
                    break;
            }
            return dizionario;
        }

        /// <summary>
        /// Modifica una string affinché possa essere usato come nome di un file; se non ci sono caratteri validi, usa predefinito
        /// </summary>
        public static string SanitizeFileName(string name, string predefinito)
        {
            char[] invalidChars = Path.GetInvalidFileNameChars();
            string sanitized = new([.. name.Where(ch => !invalidChars.Contains(ch))]);
            return string.IsNullOrWhiteSpace(sanitized) ? predefinito : sanitized.Trim();
        }

        /// <summary>
        /// Aggiungi le radici delle parole ad un testo.
        /// </summary>
        /// <param name="cartellaDeiFile">La cartella in cui si trova i file *.parole_radici che contengono le radici.</param>
        /// <param name="linguePreferite">La lingua normale del testo (radici in questa lingua hanno preferenza sulle altre).</param>
        /// <param name="elencoParoleInVersione">Tutte le parole nel testo.</param>
        /// <param name="listaRadici">Una lista di tutte le radici usate.</param>
        /// <returns>La radice di ogni parola nel testo.</returns>
        public static string[] AggiungiRadiciDaFile(string? cartellaDeiFile, string linguePreferite, string[] elencoParoleInVersione, List<string> listaRadici)
        {
            if (string.IsNullOrEmpty(cartellaDeiFile))
                return [];

            ConfrontoCI confrontoParole = new();
            string[] fileParoleRadici = Directory.GetFiles(cartellaDeiFile, "*.parole_radici");
            // i file devono essere UTF-8
            foreach (string linguaPreferita in linguePreferite.ToUpperInvariant().Split(['|'], StringSplitOptions.RemoveEmptyEntries))
            {
                if (linguaPreferita.Length >= 2)
                {
                    // far sì che la lingua del testo abbia precedenza sulle altre lingue presenti nel testo
                    bool trovato = false;
                    for (int i = 0; i < fileParoleRadici.Length; ++i)
                    {
                        if (fileParoleRadici[i].EndsWith(Path.DirectorySeparatorChar + linguaPreferita + ".parole_radici", StringComparison.OrdinalIgnoreCase))
                        {
                            (fileParoleRadici[0], fileParoleRadici[i]) = (fileParoleRadici[i], fileParoleRadici[0]);
                            trovato = true;
                            break;
                        }
                    }
                    if (trovato)
                    {
                        trovato = false;
                        for (int i = 1; i < fileParoleRadici.Length; ++i)
                        {
                            if (fileParoleRadici[i].EndsWith(Path.DirectorySeparatorChar + linguaPreferita + "1.parole_radici", StringComparison.OrdinalIgnoreCase))
                            {
                                (fileParoleRadici[1], fileParoleRadici[i]) = (fileParoleRadici[i], fileParoleRadici[1]);
                                trovato = true;
                                break;
                            }
                        }
                    }
                    if (trovato)
                    {
                        for (int i = 2; i < fileParoleRadici.Length; ++i)
                        {
                            if (fileParoleRadici[i].EndsWith(Path.DirectorySeparatorChar + linguaPreferita + "2.parole_radici", StringComparison.OrdinalIgnoreCase))
                            {
                                (fileParoleRadici[2], fileParoleRadici[i]) = (fileParoleRadici[i], fileParoleRadici[2]);
                                break;
                            }
                        }
                    }
                }
            }
            string[] paroleRadici = [];
            foreach (string fileConParoleRadici in fileParoleRadici)
            {
                string[] paroleRadiciInFile = File.ReadAllLines(fileConParoleRadici);
                Array.Resize(ref paroleRadici, paroleRadici.Length + paroleRadiciInFile.Length);
                Array.Copy(paroleRadiciInFile, 0, paroleRadici, paroleRadici.Length - paroleRadiciInFile.Length, paroleRadiciInFile.Length);
            }

            string[] radiceDiParola = new string[elencoParoleInVersione.Length];

            int indiceRadice, numeroParola;
            string[] parolaRadice;
            foreach (string s in paroleRadici)
            {
                try
                {
                    parolaRadice = s.Split('=');
                    numeroParola = Array.BinarySearch(elencoParoleInVersione, parolaRadice[0], confrontoParole);
                    // se parola è usata nel testo, e non già data una radice (perché multipli file possono dare radici diverse alla stessa parola)
                    //      dà la radice alla parola
                    if (numeroParola >= 0 && string.IsNullOrEmpty(radiceDiParola[numeroParola]))
                        radiceDiParola[numeroParola] = parolaRadice[1];
                }
                catch
                {
                    // problema con una riga in formato sbagliato (cioè senza =) - basta saltare la riga
                }
            }

            // creare la lista di tutte le radici utilizzate
            listaRadici.Add("*"); // quando una parola non ha radice
            bool esisteUnaParolaSenzaRadice = false;
            int numeroParole = radiceDiParola.Length;
            for (int i = 0; i < numeroParole; ++i)
            {
                if (String.IsNullOrEmpty(radiceDiParola[i]))
                    radiceDiParola[i] = "*";
                if (radiceDiParola[i] == "*")
                    esisteUnaParolaSenzaRadice = true;

                indiceRadice = listaRadici.BinarySearch(radiceDiParola[i], confrontoParole);
                if (indiceRadice < 0)
                    listaRadici.Insert(~indiceRadice, radiceDiParola[i]);
            }
            if (!esisteUnaParolaSenzaRadice)
                listaRadici.RemoveAt(0);

            return radiceDiParola;
        }

        public static string StripRtf(string rtf)
        {
            if (!rtf.StartsWith("{\\rtf", StringComparison.OrdinalIgnoreCase))
                return rtf;

            string text = rtf;

            // 1. Delete complete metadata/header groups (font tables, color tables, pictures, generator info, etc.)
            text = RegExTables().Replace(text, string.Empty);

            // 2 and 3. Decode Unicode and Hex escapes
            text = DecodeRtfEscapes(text);

            // 4. Convert RTF line breaks and tabs to plain spaces/newlines
            text = RegExACapo().Replace(text, "\n");
            text = RegExTab().Replace(text, "\t");

            // 5. Remove remaining control words (e.g., \b1, \i, \fs20)
            text = RegExControl().Replace(text, string.Empty);

            // 6. Remove remaining bare braces '{' and '}'
            text = RegExParentesi().Replace(text, string.Empty);

            return text.Trim();
        }

        internal static string DecodeRtfEscapes(string text)
        {
            // 2. Decode Unicode escapes \uN (e.g., \u3456? or \u-10123\'3f)
            // Matches the \u number and consumes its trailing fallback character (literal char or hex escape)
            text = RegExUnicode().Replace(text, m =>
            {
                if (short.TryParse(m.Groups[1].Value, out short codePointShort))
                {
                    // Cast to ushort to handle negative 16-bit short values in RTF (e.g., \u-10123)
                    ushort codePoint = (ushort)codePointShort;
                    return char.ConvertFromUtf32(codePoint);
                }
                return string.Empty;
            });

            // 3. Decode Hex escapes \'hh (e.g., \'a9 -> ©)
            Encoding win1252 = GetWindows1252Encoding();
            text = RegExAscii().Replace(text, m =>
            {
                byte b = Convert.ToByte(m.Groups[1].Value, 16);
                return win1252.GetString([b]);
            });

            return text;
        }

        internal static Encoding GetWindows1252Encoding()
        {
            try
            {
                return Encoding.GetEncoding(1252);
            }
            catch
            {
                // Fallback for modern .NET (.NET Core / 5+) where Windows code pages aren't registered by default
                Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
                return Encoding.GetEncoding(1252);
            }
        }

        [GeneratedRegex(@"{\\fonttbl.*?}|{\\colortbl.*?}|{\\stylesheet.*?}|{\\pict.*?}|{\\\*\\.*?}", RegexOptions.Singleline
        )]
        private static partial Regex RegExTables();
        [GeneratedRegex(@"\\u(-?\d+)\s?(\\'[0-9a-fA-F]{2}|.)?")]
        private static partial Regex RegExUnicode();
        [GeneratedRegex(@"\\'([0-9a-fA-F]{2})")]
        private static partial Regex RegExAscii();
        [GeneratedRegex(@"\\par\b\s?|\\line\b\s?")]
        private static partial Regex RegExACapo();
        [GeneratedRegex(@"\\tab\b\s?")]
        private static partial Regex RegExTab();
        [GeneratedRegex(@"\\[a-zA-Z0-9-]+\b\s?")]
        private static partial Regex RegExControl();
        [GeneratedRegex(@"[{}]")]
        private static partial Regex RegExParentesi();
    }

    class InfoBranoParallelo
    {
        internal string titolo = "";
        internal string[] brani = [];
    }

    public class InfoBraniParalleli
    {
        internal string nome = "";
        internal string nomeInglese = "";
        internal string versione = "";
        internal string nomeFile = "";
        internal Collection<string> nomiColonne = [];
        internal Collection<InfoBranoParallelo> braniParalleli = [];
    }
}