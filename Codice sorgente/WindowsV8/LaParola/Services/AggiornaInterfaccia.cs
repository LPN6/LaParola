using AvalonDock.Layout;
using LaParola.ToolViews;
using LaParola.Utilities;
using static LaParola.Utilities.Funzioni;
using System.Collections.ObjectModel;
using System.Globalization;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Xml;

namespace LaParola.Services
{
    internal class AggiornaInterfaccia
    {
        private static MainWindow Genitore => (MainWindow)Application.Current.MainWindow;
        internal static List<MenuItem> menuBraniParalleli = [];
        // Store tuples of parsed KeyGestures and their corresponding MenuItems
        internal static List<SegnalibroFileData> menuSegnalibri = [];

        public static void AggiornaMenuVisualizza()
        {
            Collection<string> versioni = MainWindow.Testi.NomiVersioni(TestoTipi.Bibbia);

            if (versioni.Count == 1)
            {
                // CASO 1: Una sola Bibbia. Trasformiamo il menu in un pulsante diretto.
                Genitore.MenuVisualizzaBibbia.Header = versioni[0]; // Sostituisce il testo generico "Bibbia" con es. "Nuova Riveduta"
                Genitore.MenuVisualizzaBibbia.ItemsSource = null;     // Rimuove il sottomenu a tendina
                Genitore.MenuVisualizzaBibbia.Visibility = Visibility.Visible; // Ensure it's visible if it was hidden before
            }
            else if (versioni.Count == 0)
            {
                // CASO 2: Nessuna Bibbia disponibile. Nascondiamo il menu.
                Genitore.MenuVisualizzaBibbia.Visibility = Visibility.Collapsed;
            }
            else
            {
                // CASO 3: Più Bibbie disponibili. Manteniamo il comportamento standard con sottomenu.
                Genitore.MenuVisualizzaBibbia.Header = ((string)(Application.Current.TryFindResource("MenuVisualizzaBibbia") ?? "_Bible")); // Reset to default generic string resource
                Genitore.MenuVisualizzaBibbia.ItemsSource = versioni;
                Genitore.MenuVisualizzaBibbia.Visibility = Visibility.Visible;
            }

            Collection<string> commentari = MainWindow.Testi.NomiVersioni(TestoTipi.Commentario);
            if (commentari.Count == 1)
            {
                Genitore.MenuVisualizzaCommentario.Header = commentari[0]; // Sostituisce il testo generico "Bibbia" con es. "Nuova Riveduta"
                Genitore.MenuVisualizzaCommentario.ItemsSource = null;     // Rimuove il sottomenu a tendina
                Genitore.MenuVisualizzaCommentario.Visibility = Visibility.Visible; // Ensure it's visible if it was hidden before
            }
            else if (commentari.Count == 0)
            {
                Genitore.MenuVisualizzaCommentario.Visibility = Visibility.Collapsed;
            }
            else
            {
                Genitore.MenuVisualizzaCommentario.Header = ((string)(Application.Current.TryFindResource("MenuVisualizzaCommentario") ?? "_Commentary")); // Reset to default generic string resource
                Genitore.MenuVisualizzaCommentario.ItemsSource = commentari;
                Genitore.MenuVisualizzaCommentario.Visibility = Visibility.Visible;
            }

            Collection<string> dizionari = MainWindow.Testi.NomiVersioni(TestoTipi.Dizionario);
            if (dizionari.Count == 1)
            {
                Genitore.MenuVisualizzaDizionario.Header = dizionari[0];
                Genitore.MenuVisualizzaDizionario.ItemsSource = null;
                Genitore.MenuVisualizzaDizionario.Visibility = Visibility.Visible;
            }
            else if (dizionari.Count == 0)
            {
                Genitore.MenuVisualizzaDizionario.Visibility = Visibility.Collapsed;
            }
            else
            {
                Genitore.MenuVisualizzaDizionario.Header = ((string)(Application.Current.TryFindResource("MenuVisualizzaDizionario") ?? "_Dictionary")); // Reset to default generic string resource
                Genitore.MenuVisualizzaDizionario.ItemsSource = dizionari;
                Genitore.MenuVisualizzaDizionario.Visibility = Visibility.Visible;
            }

            Collection<string> libri = MainWindow.Testi.NomiVersioni(TestoTipi.Libro);
            if (libri.Count == 1)
            {
                Genitore.MenuVisualizzaLibro.Header = libri[0];
                Genitore.MenuVisualizzaLibro.ItemsSource = null;
                Genitore.MenuVisualizzaLibro.Visibility = Visibility.Visible;
            }
            else if (libri.Count == 0)
            {
                Genitore.MenuVisualizzaLibro.Visibility = Visibility.Collapsed;
            }
            else
            {
                Genitore.MenuVisualizzaLibro.Header = ((string)(Application.Current.TryFindResource("MenuVisualizzaLibro") ?? "_Book")); // Reset to default generic string resource
                Genitore.MenuVisualizzaLibro.ItemsSource = libri;
                Genitore.MenuVisualizzaLibro.Visibility = Visibility.Visible;
            }
        }

        internal static void AggiornaTestiNellInterfaccia()
        {
            // Find the TextGenerator and Search and Options and Concordance tools window via its ContentId and refresh its layout
            if (Genitore.FindName("Dock") is AvalonDock.DockingManager dock)
            {
                LayoutAnchorable? searchAnchorable = dock.Layout.Descendents()
                    .OfType<LayoutAnchorable>()
                    .FirstOrDefault(a => a.ContentId == "tool.search");

                if (searchAnchorable?.Content is SearchToolView searchView)
                {
                    searchView.AggiornaVersioniDisponibili();
                }

                LayoutAnchorable? textGenAnchorable = dock.Layout.Descendents()
                    .OfType<LayoutAnchorable>()
                    .FirstOrDefault(a => a.ContentId == "tool.textgen");

                if (textGenAnchorable?.Content is TextGeneratorToolView textGenView)
                {
                    textGenView.AggiornaVersioniDisponibili();
                }

                LayoutAnchorable? creaChiaveAnchorable = dock.Layout.Descendents()
                    .OfType<LayoutAnchorable>()
                    .FirstOrDefault(a => a.ContentId == "tool.creachiave");

                if (creaChiaveAnchorable?.Content is CreaChiaveToolView creaChiaveView)
                {
                    creaChiaveView.AggiornaVersioniDisponibili();
                }

                LayoutAnchorable? braniSimiliAnchorable = dock.Layout.Descendents()
                    .OfType<LayoutAnchorable>()
                    .FirstOrDefault(a => a.ContentId == "tool.branisimili");

                if (braniSimiliAnchorable?.Content is BraniSimiliToolView braniSimiliView)
                {
                    braniSimiliView.AggiornaVersioniDisponibili();
                }

                LayoutDocument? opzioniDocument = dock.Layout.Descendents()
                    .OfType<LayoutDocument>()
                    .FirstOrDefault(a => a.ContentId == "tool.options");

                if (opzioniDocument?.Content is OptionsToolView opzioniView)
                {
                    opzioniView.InitializeTextsPreferences();
                }

                LayoutDocument? bibliotecaDocument = dock.Layout.Descendents()
                    .OfType<LayoutDocument>()
                    .FirstOrDefault(a => a.ContentId == "tool.library");

                if (bibliotecaDocument?.Content is LibraryToolView bibliotecaView)
                {
                    bibliotecaView.LoadLibraryData();
                }

                LayoutDocument? aggiungiTestiDocument = dock.Layout.Descendents()
                    .OfType<LayoutDocument>()
                    .FirstOrDefault(a => a.ContentId == "tool.aggiungitesti");

                if (aggiungiTestiDocument?.Content is AggiungiTesti aggiungiTestiView)
                {
                    aggiungiTestiView.PopolaGriglia();
                    aggiungiTestiView.AggiornaConteggioStato();
                }
            }

            AggiornaMenuVisualizza();
        }

        internal static async Task CreaMenuParalleliAsync()
        {
            string linguaInterfaccia = MainWindow.settings.Lingua;
            if (linguaInterfaccia.Length >= 2)
                linguaInterfaccia = linguaInterfaccia[..2];

            string[] directories =
            [
                Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "LaParola", "Paralleli"),
                Path.Combine(AppContext.BaseDirectory, "Paralleli")
            ];

            List<ParalleloParsedItem> parsedItems = await Task.Run(
                () => ParseParalleliDirectories(directories, linguaInterfaccia));

            PopolaMenuParalleli(parsedItems);
        }

        private static void PopolaMenuParalleli(List<ParalleloParsedItem> parsedItems)
        {
            menuBraniParalleli = [];
            Genitore.MenuStrumentiParalleli.Items.Clear();

            KeyGestureConverter kgc = new();

            foreach (ParalleloParsedItem item in parsedItems)
            {
                MenuItem voce = new()
                {
                    Header = item.Info.nome,
                    ToolTip = item.Descrizione,
                    Tag = item.Info
                };
                voce.Click += Genitore.ParalleliSubMenu_Click;

                if (!string.IsNullOrEmpty(item.Scorciatoia))
                {
                    try
                    {
                        if (kgc.ConvertFromInvariantString(item.Scorciatoia) is KeyGesture gesture)
                        {
                            voce.InputGestureText = gesture.GetDisplayStringForCulture(CultureInfo.CurrentUICulture);
                            Genitore.ShortcutRegistry.Add((gesture, voce));
                        }
                    }
                    catch
                    {
                        // Ignore invalid shortcuts without skipping the menu item
                    }
                }

                menuBraniParalleli.Add(voce);
                Genitore.MenuStrumentiParalleli.Items.Add(voce);
            }

            Genitore.MenuStrumentiParalleli.Visibility = Genitore.MenuStrumentiParalleli.Items.Count == 0
                ? Visibility.Collapsed
                : Visibility.Visible;
        }

        private sealed record ParalleloParsedItem(
            InfoBraniParalleli Info,
            string Descrizione,
            string Scorciatoia);

        private static List<ParalleloParsedItem> ParseParalleliDirectories(string[] directories, string linguaInterfaccia)
        {
            List<ParalleloParsedItem> risultato = [];

            foreach (string rawDir in directories)
            {
                string directory = rawDir;
                if (!Directory.Exists(directory))
                    continue;

                string[] fileTrovati = Directory.GetFiles(directory, "*.xml");
                Array.Sort(fileTrovati);

                foreach (string fileTrovato in fileTrovati)
                {
                    try
                    {
                        XmlDocument xd = new();
                        xd.Load(fileTrovato);

                        XmlNode? nodoPrincipale = xd.SelectSingleNode("parallels");
                        if (nodoPrincipale == null)
                            continue;

                        InfoBraniParalleli info = new()
                        {
                            nome = InnerTextInLingua(nodoPrincipale, "name", linguaInterfaccia),
                            nomeInglese = InnerTextInLingua(nodoPrincipale, "name", "en"),
                            nomeFile = fileTrovato,
                            versione = InnerTextInLingua(nodoPrincipale, "version", linguaInterfaccia)
                        };

                        string descrizione = InnerTextInLingua(nodoPrincipale, "description", linguaInterfaccia);
                        string scorciatoia = NormalizeShortcut(
                            InnerTextInLingua(nodoPrincipale, "shortcut", linguaInterfaccia));

                        XmlNode? sottoNodoCol = nodoPrincipale.SelectSingleNode("columns");
                        if (sottoNodoCol != null)
                        {
                            XmlNodeList? colonne = sottoNodoCol.SelectNodes("column");
                            if (colonne != null)
                            {
                                foreach (XmlNode colonna in colonne)
                                {
                                    info.nomiColonne.Add(InnerTextInLingua(colonna, "name", linguaInterfaccia));
                                }
                            }
                        }
                        int numeroColonne = info.nomiColonne.Count;

                        XmlNode? sottoNodoPass = nodoPrincipale.SelectSingleNode("passages");
                        if (sottoNodoPass != null)
                        {
                            XmlNodeList? brani = sottoNodoPass.SelectNodes("passage");
                            if (brani != null)
                            {
                                foreach (XmlNode branoNode in brani)
                                {
                                    XmlNodeList? nodiTesti = branoNode.SelectNodes("columntext");
                                    string[] riferimentiDelBrano = new string[numeroColonne];

                                    if (nodiTesti != null)
                                    {
                                        foreach (XmlNode nodo in nodiTesti)
                                        {
                                            XmlAttribute? colAttr = nodo.Attributes?["column"];
                                            if (colAttr != null &&
                                                int.TryParse(colAttr.Value, NumberStyles.Integer, CultureInfo.InvariantCulture, out int colNum))
                                            {
                                                int numeroColonna = colNum - 1;
                                                if (numeroColonna >= 0 && numeroColonna < numeroColonne)
                                                {
                                                    riferimentiDelBrano[numeroColonna] = MainWindow.Testi.ConvertiRiferimentoDa3Numeri(nodo.InnerText);
                                                }
                                            }
                                        }
                                    }

                                    InfoBranoParallelo infoBrano = new()
                                    {
                                        titolo = InnerTextInLingua(branoNode, "title", linguaInterfaccia),
                                        brani = riferimentiDelBrano
                                    };

                                    info.braniParalleli.Add(infoBrano);
                                }
                            }
                        }

                        risultato.Add(new ParalleloParsedItem(info, descrizione, scorciatoia));
                    }
                    catch
                    {
                        // XML parsing or loading error, skip file
                    }
                }
            }

            return risultato;
        }

        private static string NormalizeShortcut(string? scorciatoia)
        {
            if (string.IsNullOrWhiteSpace(scorciatoia))
                return string.Empty;

            string formatted = scorciatoia.ToUpperInvariant().Replace('-', '+');
            formatted = formatted.Replace("MAIUS+", "SHIFT+").Replace("MAIUSC+", "SHIFT+");
            return formatted.Replace("CONTROL+", "Ctrl+")
                            .Replace("ALT+", "Alt+")
                            .Replace("SHIFT+", "Shift+");
        }

        internal static async Task CreaMenuSegnalibriAsync()
        {
            string linguaInterfaccia = MainWindow.settings.Lingua;
            if (linguaInterfaccia.Length >= 2)
                linguaInterfaccia = linguaInterfaccia[..2];

            // Read Testi properties/lists on the UI thread before background work
            string bibbiaDaUsare = MainWindow.settings.UltimaBibbiaCompleta;
            if (string.IsNullOrEmpty(bibbiaDaUsare))
            {
                Collection<string> versioniBibbia = MainWindow.Testi.NomiVersioni(TestoTipi.Bibbia);
                if (versioniBibbia.Count > 0)
                    bibbiaDaUsare = versioniBibbia[0];
            }

            string[] directories =
            [
                Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "LaParola", "Segnalibri"),
                Path.Combine(AppContext.BaseDirectory, "Segnalibri")
            ];

            SegnalibriLoadResult data = await Task.Run(
                () => ParseSegnalibriData(directories, linguaInterfaccia, bibbiaDaUsare));

            PopolaMenuSegnalibri(data);
        }

        private static void PopolaMenuSegnalibri(SegnalibriLoadResult data)
        {
            while (Genitore.MenuVisualizzaSegnalibro.Items.Count >= 7) // per lasciare il separatore e le voci Capitoli e Modifica
                Genitore.MenuVisualizzaSegnalibro.Items.RemoveAt(4); // per lasciare i segnalibri veloci

            Genitore.MenuVisualizzaSegnalibroCapitoliAT1.Items.Clear();
            Genitore.MenuVisualizzaSegnalibroCapitoliAT2.Items.Clear();
            Genitore.MenuVisualizzaSegnalibroCapitoliNT.Items.Clear();

            if (string.IsNullOrEmpty(data.BibbiaDaUsare))
            {
                Genitore.MenuVisualizzaSegnalibroCapitoli.IsEnabled = false;
            }
            else
            {
                Genitore.MenuVisualizzaSegnalibroCapitoli.IsEnabled = true;

                foreach (LibroCapitoliData libro in data.LibriCapitoli)
                {
                    MenuItem voceLibro = new()
                    {
                        Header = libro.NomeLibro
                    };

                    foreach (CapitoloVoceData capitolo in libro.Capitoli)
                    {
                        MenuItem voceCapitolo = new()
                        {
                            Header = capitolo.Header,
                            Tag = capitolo.Tag
                        };
                        voceCapitolo.Click += MainWindow.SegnalibroVoce_Click;
                        voceLibro.Items.Add(voceCapitolo);
                    }

                    MenuItem targetMenu = libro.LibroIndex switch
                    {
                        <= 21 => Genitore.MenuVisualizzaSegnalibroCapitoliAT1,
                        <= 46 => Genitore.MenuVisualizzaSegnalibroCapitoliAT2,
                        _ => Genitore.MenuVisualizzaSegnalibroCapitoliNT
                    };

                    targetMenu.Items.Add(voceLibro);
                }
            }

            foreach (SegnalibroFileData file in data.FileSegnalibri)
            {
                MenuItem voce = new()
                {
                    Header = file.Header,
                    ToolTip = file.ToolTip,
                    Tag = file.Tag
                };

                int insertIndex = Math.Max(0, Genitore.MenuVisualizzaSegnalibro.Items.Count - 2);
                Genitore.MenuVisualizzaSegnalibro.Items.Insert(insertIndex, voce);

                AggiungiSottoMenuSegnalibri(file.Voci, voce);
            }

            if (Genitore.SegnalibriView is SegnalibriToolView view)
            {
                view.AggiornaListaSegnalibri();
            }

            List<GruppoSegnalibroRiferimenti> gruppiSegnalibri = [.. data.FileSegnalibri.Select(file =>
                {
                    string percorsoFile = file.Tag.Split('|', StringSplitOptions.RemoveEmptyEntries)[0];
                    return new GruppoSegnalibroRiferimenti(
                        Nome: file.Header,
                        PercorsoFile: percorsoFile,
                        Riferimenti: RaccogliRiferimenti(file.Voci));
                })];

            if (Genitore.SearchView is SearchToolView searchView)
            {
                searchView.AggiornaGruppiSegnalibri(gruppiSegnalibri);
            }
        }

        private static void AggiungiSottoMenuSegnalibri(List<SegnalibroVoceData> voci, MenuItem voceMenu)
        {
            foreach (SegnalibroVoceData voceData in voci)
            {
                MenuItem sottoVoce = new()
                {
                    Header = voceData.Nome,
                    Tag = voceData.Riferimento
                };
                sottoVoce.Click += MainWindow.SegnalibroVoce_Click;

                voceMenu.Items.Add(sottoVoce);
                AggiungiSottoMenuSegnalibri(voceData.SottoVoci, sottoVoce);
            }
        }

        public sealed record CapitoloVoceData(
            string Header,
            string Tag);

        public sealed record LibroCapitoliData(
            byte LibroIndex,
            string NomeLibro,
            List<CapitoloVoceData> Capitoli);

        public sealed record SegnalibroVoceData(
            string Nome,
            string Riferimento,
            List<SegnalibroVoceData> SottoVoci);

        public sealed record SegnalibroFileData(
            string Header,
            string ToolTip,
            string Tag,
            List<SegnalibroVoceData> Voci);

        private sealed record SegnalibriLoadResult(
            string BibbiaDaUsare,
            List<LibroCapitoliData> LibriCapitoli,
            List<SegnalibroFileData> FileSegnalibri);

        public sealed record GruppoSegnalibroRiferimenti(
            string Nome,
            string PercorsoFile,
            IReadOnlyList<string> Riferimenti);

        private static SegnalibriLoadResult ParseSegnalibriData(
            string[] directories,
            string linguaInterfaccia,
            string bibbiaDaUsare)
        {
            menuSegnalibri = [];
            List<LibroCapitoliData> libriCapitoli = [];

            if (!string.IsNullOrEmpty(bibbiaDaUsare))
            {
                for (byte i = 1; i <= 73; ++i)
                {
                    int capitoliInLibro = MainWindow.Testi.CapitoliInLibro(i, bibbiaDaUsare);
                    if (capitoliInLibro <= 0)
                        continue;

                    string nomeLibro = MainWindow.Testi.GetLibroNome(i);
                    List<CapitoloVoceData> capitoli = new(capitoliInLibro);

                    for (int j = 1; j <= capitoliInLibro; ++j)
                    {
                        string capStr = j.ToString(CultureInfo.InvariantCulture);
                        string libStr = i.ToString(CultureInfo.InvariantCulture);
                        capitoli.Add(new CapitoloVoceData(
                            Header: $"{nomeLibro} {capStr}",
                            Tag: $"{libStr} {capStr} 1"));
                    }

                    libriCapitoli.Add(new LibroCapitoliData(i, nomeLibro, capitoli));
                }
            }

            //List<SegnalibroFileData> fileSegnalibri = [];

            foreach (string rawDir in directories)
            {
                string directory = rawDir;
                if (!Directory.Exists(directory))
                    continue;

                string[] fileTrovati = Directory.GetFiles(directory, "*.xml");
                Array.Sort(fileTrovati);

                foreach (string fileTrovato in fileTrovati)
                {
                    try
                    {
                        XmlDocument xd = new();
                        xd.Load(fileTrovato);

                        XmlNode? nodoPrincipale = xd.SelectSingleNode("bookmarks");
                        if (nodoPrincipale is null)
                            continue;

                        menuSegnalibri.Add(new SegnalibroFileData(
                            Header: InnerTextInLingua(nodoPrincipale, "name", linguaInterfaccia),
                            ToolTip: InnerTextInLingua(nodoPrincipale, "description", linguaInterfaccia),
                            Tag: $"{fileTrovato}|{InnerTextInLingua(nodoPrincipale, "version", linguaInterfaccia)}|{InnerTextInLingua(nodoPrincipale, "name", "en")}",
                            Voci: ParseSottoSegnalibri(nodoPrincipale, linguaInterfaccia)));
                    }
                    catch
                    {
                        // errore nell'XML, saltiamo il file
                    }
                }
            }

            return new SegnalibriLoadResult(bibbiaDaUsare, libriCapitoli, menuSegnalibri);
        }

        private static List<SegnalibroVoceData> ParseSottoSegnalibri(XmlNode nodo, string linguaInterfaccia)
        {
            List<SegnalibroVoceData> voci = [];
            XmlNodeList? sottoNodi = nodo.SelectNodes("bookmark");
            if (sottoNodi is null || sottoNodi.Count == 0)
                return voci;

            foreach (XmlNode sottoNodo in sottoNodi)
            {
                voci.Add(new SegnalibroVoceData(
                    Nome: InnerTextInLingua(sottoNodo, "name", linguaInterfaccia),
                    Riferimento: InnerTextInLingua(sottoNodo, "reference", linguaInterfaccia),
                    SottoVoci: ParseSottoSegnalibri(sottoNodo, linguaInterfaccia)));
            }

            return voci;
        }

        private static List<string> RaccogliRiferimenti(IEnumerable<SegnalibroVoceData> voci)
        {
            List<string> riferimenti = [];
            RaccogliRiferimentiRicorsivo(voci, riferimenti);
            return riferimenti;
        }

        private static void RaccogliRiferimentiRicorsivo(IEnumerable<SegnalibroVoceData> voci, List<string> destinazione)
        {
            foreach (SegnalibroVoceData voce in voci)
            {
                if (!string.IsNullOrWhiteSpace(voce.Riferimento))
                {
                    destinazione.Add(voce.Riferimento);
                }

                if (voce.SottoVoci.Count > 0)
                {
                    RaccogliRiferimentiRicorsivo(voce.SottoVoci, destinazione);
                }
            }
        }
    }
}
