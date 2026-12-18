using LaParola.Dialogs;
using LaParola.Services;
using LaParola.Utilities;
using static LaParola.Utilities.Funzioni;
using System.Globalization;
using System.IO;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using System.Xml.Linq;
using static LaParola.Services.AggiornaInterfaccia;

namespace LaParola.ToolViews
{
    public partial class SearchToolView : UserControl
    {
        public SearchToolView()
        {
            InitializeComponent();

            AggiornaVersioniDisponibili();

            RicercaPulsanteStato();

            expWordPicker.IsExpanded = MainWindow.settings.RicercaScegliParolaAperta;
        }

        public void AggiornaVersioniDisponibili()
        {
            cbVersione.Items.Clear();
            string s = MainWindow.settings.RicercaTestoSelezionato;
            foreach (string v in MainWindow.Testi.NomiVersioni())
            {
                cbVersione.Items.Add(v);
                if (v == s)
                {
                    cbVersione.SelectedIndex = cbVersione.Items.Count - 1;
                }
            }

            if (cbVersione.Items.Count > 0)
            {
                if (cbVersione.SelectedIndex == -1)
                    cbVersione.SelectedIndex = 0;
            }
        }

        private IReadOnlyList<GruppoSegnalibroRiferimenti> _gruppiSegnalibri = [];

        internal void AggiornaGruppiSegnalibri(IReadOnlyList<GruppoSegnalibroRiferimenti> gruppi, string? selezionaNomeOPercorso = null)
        {
            _gruppiSegnalibri = gruppi;

            string? targetSelection = selezionaNomeOPercorso
                ?? (cbSegnalibri.SelectedItem as GruppoSegnalibroRiferimenti)?.PercorsoFile;

            List<GruppoSegnalibroRiferimenti> ordinati = [.. gruppi.OrderBy(g => g.Nome, StringComparer.CurrentCultureIgnoreCase)];

            cbSegnalibri.DisplayMemberPath = nameof(GruppoSegnalibroRiferimenti.Nome);
            cbSegnalibri.ItemsSource = ordinati;

            if (!string.IsNullOrWhiteSpace(targetSelection))
            {
                GruppoSegnalibroRiferimenti? match = ordinati.FirstOrDefault(g =>
                    string.Equals(g.PercorsoFile, targetSelection, StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(g.Nome, targetSelection, StringComparison.CurrentCultureIgnoreCase));

                if (match is not null)
                {
                    cbSegnalibri.SelectedItem = match;
                    return;
                }
            }

            if (cbSegnalibri.SelectedIndex < 0 && ordinati.Count > 0)
            {
                cbSegnalibri.SelectedIndex = 0;
            }
        }

        private void HelpFlyout_OnHelpClicked(object sender, RoutedEventArgs e)
        {
            MainWindow.MostraGuida((string)(Application.Current.TryFindResource("RicercaTitolo") ?? "Search"));
        }

        private void AiutoEspressione_Click(object sender, RoutedEventArgs e)
        {
            FlowDocument doc = new()
            {
                FontFamily = new FontFamily("Georgia"),
                FontSize = 14
            };
            string testo = (string)(Application.Current.TryFindResource("RicercaEspressioneAiutoLungo") ?? "Help");

            TextRange range = new(doc.ContentStart, doc.ContentEnd);
            using MemoryStream ms = new(Encoding.UTF8.GetBytes(testo));
            range.Load(ms, DataFormats.Rtf);

            App.DockingHost.OpenEditorDocument(doc, (string)(Application.Current.TryFindResource("RicercaEspressioneAiutoTitolo") ?? "Help for the Search Expression"), "");
        }

        private void Versione_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            string versioneSelezionata = cbVersione.SelectedItem as string ?? "";
            if (string.IsNullOrEmpty(versioneSelezionata))
                return;

            MainWindow.settings.RicercaTestoSelezionato = versioneSelezionata;
            TestoTipi tipoSelezionata = MainWindow.Testi.Info(versioneSelezionata).Tipo;
            if ((tipoSelezionata & TestoTipi.Commentario) == TestoTipi.Commentario || (tipoSelezionata & TestoTipi.Bibbia) == TestoTipi.Bibbia)
            {
                GbBrano.Visibility = Visibility.Visible;
                chkSalvaInSegnalibri.Visibility = Visibility.Visible;
            }
            else
            {
                GbBrano.Visibility = Visibility.Collapsed;
                chkSalvaInSegnalibri.Visibility = Visibility.Collapsed;
            }
            PopulateWordAndRootLists();
        }

        private async void BtnNuovoSegnalibro_Click(object sender, RoutedEventArgs e)
        {
            InputDialog dialogNome = new(
                prompt: (string)(Application.Current.TryFindResource("RicercaBranoSegnalibriNuovoName") ?? "Type the name of the new bookmark:"),
                windowTitle: (string)(Application.Current.TryFindResource("RicercaBranoSegnalibriNuovoTitolo") ?? "New Bookmark"),
                suggestion: ""
            )
            {
                Owner = Window.GetWindow(this)
            };

            if (dialogNome.ShowDialog() != true)
            {
                return;
            }
            string nomeSL = dialogNome.InputText.Trim();
            if (string.IsNullOrEmpty(nomeSL))
                return;

            InputDialog dialogRiferimento = new(
                prompt: (string)(Application.Current.TryFindResource("RicercaBranoSegnalibriNuovoRiferimento") ?? "Type the Bible reference of the new bookmark:"),
                windowTitle: (string)(Application.Current.TryFindResource("RicercaBranoSegnalibriNuovoTitolo") ?? "New Bookmark"),
                suggestion: ""
            )
            {
                Owner = Window.GetWindow(this)
            };

            if (dialogRiferimento.ShowDialog() != true)
            {
                return;
            }
            string riferimentoSL = dialogRiferimento.InputText.Trim();

            Riferimento riferimento = MainWindow.Testi.ConvertiRiferimento(riferimentoSL);
            if (riferimento.Count == 0)
            {
                string msgRiferimentoNonValido = Application.Current.TryFindResource("RicercaBranoSegnalibriNuovoRiferimentoNonValido") as string
                            ?? "The entered Bible reference is not valid.";
                string titoloErrore = Application.Current.TryFindResource("Errore") as string ?? "Error";
                MessageBoxLPN.Show(Application.Current.MainWindow, msgRiferimentoNonValido, titoloErrore);
                return;
            }

            string cartellaSegnalibri = Path.Combine(SettingsService.CartellaDati, "Segnalibri");
            Directory.CreateDirectory(cartellaSegnalibri);

            string predefinito = Application.Current.TryFindResource("RicercaSalvaSegnalibroSegnalibro") as string ?? "Bookmark";
            string nomeFileBase = SanitizeFileName(nomeSL, predefinito);
            string percorsoFile = Path.Combine(cartellaSegnalibri, $"{nomeFileBase}.xml");

            if (File.Exists(percorsoFile))
            {
                int count = 1;
                string candidato;
                do
                {
                    candidato = Path.Combine(
                        cartellaSegnalibri,
                        $"{nomeFileBase}{count.ToString(CultureInfo.InvariantCulture)}.xml");
                    count++;
                } while (File.Exists(candidato));

                percorsoFile = candidato;
            }

            XElement root = new("bookmarks",
                    new XElement("name", nomeSL),
                    new XElement("description", string.Empty));

            foreach (byte[] brano in riferimento.Brani)
            {
                string nomeBrano = MainWindow.Testi.NormalizzaRiferimento(new Riferimento(brano));
                string rifTesto = string.Join(" ",
                    brano[0].ToString(CultureInfo.InvariantCulture),
                    brano[1].ToString(CultureInfo.InvariantCulture),
                    brano[2].ToString(CultureInfo.InvariantCulture),
                    brano[3].ToString(CultureInfo.InvariantCulture),
                    brano[4].ToString(CultureInfo.InvariantCulture),
                    brano[5].ToString(CultureInfo.InvariantCulture));

                root.Add(new XElement("bookmark",
                    new XElement("name", nomeBrano),
                    new XElement("reference", rifTesto)));
            }

            XDocument doc = new(new XDeclaration("1.0", "utf-8", null), root);
            await File.WriteAllTextAsync(percorsoFile, doc.ToString(), Encoding.UTF8);

            await CreaMenuSegnalibriAsync();

            if (cbSegnalibri.ItemsSource is IEnumerable<GruppoSegnalibroRiferimenti> gruppi)
            {
                GruppoSegnalibroRiferimenti? match = gruppi.FirstOrDefault(g =>
                    string.Equals(g.PercorsoFile, percorsoFile, StringComparison.OrdinalIgnoreCase));

                if (match is not null)
                {
                    cbSegnalibri.SelectedItem = match;
                }
            }
        }

        private void Espressione_KeyUp(object sender, KeyEventArgs e)
        {
            RicercaPulsanteStato();
        }

        private void RicercaPulsanteStato()
        {
            btnRicerca.IsEnabled = !string.IsNullOrWhiteSpace(tbEspressione.Text) && !string.IsNullOrEmpty(cbVersione.SelectedItem as string);
        }

        private async void Generate_Click(object sender, RoutedEventArgs e)
        {
            string espressione = tbEspressione.Text;
            string versioneSelezionata = cbVersione.SelectedItem as string ?? "";
            string branoDaRicercare = "";
            if (GbBrano.Visibility == Visibility.Collapsed || rbBrano.IsChecked == true)
            {
                branoDaRicercare = tbBrano.Text;
            }
            else if (rbSezione.IsChecked == true)
            {
                int sezione = cbSezione.SelectedIndex;
                switch (sezione)
                {
                    case 0:
                        branoDaRicercare = "";
                        break;
                    case 1: // AT
                        branoDaRicercare = MainWindow.Testi.GetLibroNome(1) + "-" + MainWindow.Testi.GetLibroNome(46);
                        break;
                    case 2: // NT
                        branoDaRicercare = MainWindow.Testi.GetLibroNome(47) + "-" + MainWindow.Testi.GetLibroNome(73);
                        break;
                    case 3: // Pentateuco
                        branoDaRicercare = MainWindow.Testi.GetLibroNome(1) + "-" + MainWindow.Testi.GetLibroNome(5);
                        break;
                    case 4: // storici
                        branoDaRicercare = MainWindow.Testi.GetLibroNome(1) + "-" + MainWindow.Testi.GetLibroNome(21);
                        break;
                    case 5: // scritti
                        branoDaRicercare = MainWindow.Testi.GetLibroNome(22) + "-" + MainWindow.Testi.GetLibroNome(28);
                        break;
                    case 6: // profeti
                        branoDaRicercare = MainWindow.Testi.GetLibroNome(29) + "-" + MainWindow.Testi.GetLibroNome(46);
                        break;
                    case 7: // Vangeli
                        branoDaRicercare = MainWindow.Testi.GetLibroNome(47) + "-" + MainWindow.Testi.GetLibroNome(50);
                        break;
                    case 8: // Vangeli e Atti
                        branoDaRicercare = MainWindow.Testi.GetLibroNome(47) + "-" + MainWindow.Testi.GetLibroNome(51);
                        break;
                    case 9: // lettere
                        branoDaRicercare = MainWindow.Testi.GetLibroNome(52) + "-" + MainWindow.Testi.GetLibroNome(73);
                        break;
                    case 10: // lettere di Paolo
                        branoDaRicercare = MainWindow.Testi.GetLibroNome(52) + "-" + MainWindow.Testi.GetLibroNome(64);
                        break;
                    case 11: // lettere di altri
                        branoDaRicercare = MainWindow.Testi.GetLibroNome(65) + "-" + MainWindow.Testi.GetLibroNome(73);
                        break;
                    default: // cerca in tutto il testo
                        break;
                }
            }
            else // rbSegnalibri
            {
                IReadOnlyList<string> riferimenti = (cbSegnalibri.SelectedItem as GruppoSegnalibroRiferimenti)?.Riferimenti ?? [];
                Riferimento segnalibroComeRiferimento = new();
                foreach (string riferimento in riferimenti)
                {
                    foreach (string singolo in riferimento.Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
                    {
                        if (!TryParseRiferimento6Byte(singolo, out byte[] brano))
                            continue;
                        segnalibroComeRiferimento.AggiungiBrano(brano);
                    }
                }
                segnalibroComeRiferimento = MainWindow.Testi.ConvertiDaStandard(segnalibroComeRiferimento, cbVersione.SelectedValue as string ?? "");
                branoDaRicercare = MainWindow.Testi.NormalizzaRiferimento(segnalibroComeRiferimento, RiferimentoFormato.AbbreviazioneRiconosciuta);
            }

            Riferimento? versettiConFrase = await RicercaInEditorAsync(espressione, versioneSelezionata, branoDaRicercare);

            if (chkSalvaInSegnalibri.Visibility != Visibility.Visible || chkSalvaInSegnalibri.IsChecked != true || versettiConFrase == null || versettiConFrase.Count == 0)
                return;

            string cartellaSegnalibri = Path.Combine(SettingsService.CartellaDati, "Segnalibri");
            Directory.CreateDirectory(cartellaSegnalibri);

            string predefinito = Application.Current.TryFindResource("RicercaSalvaSegnalibroRicerca") as string ?? "Search";
            string nomeFileBase = SanitizeFileName(espressione, predefinito);

            string percorsoFile = Path.Combine(cartellaSegnalibri, $"{nomeFileBase}.xml");
            if (File.Exists(percorsoFile))
            {
                int count = 1;
                string candidato;
                do
                {
                    candidato = Path.Combine(cartellaSegnalibri, $"{nomeFileBase}{count.ToString(CultureInfo.InvariantCulture)}.xml");
                    count++;
                } while (File.Exists(candidato));

                percorsoFile = candidato;
            }

            string desc1 = Application.Current.TryFindResource("RicercaSalvaSegnalibroDescrizione1") as string ?? "Search results for";
            string desc2 = Application.Current.TryFindResource("RicercaSalvaSegnalibroDescrizione2") as string ?? "in";

            string descrizione = string.IsNullOrWhiteSpace(branoDaRicercare)
                ? $"{desc1} {espressione}"
                : $"{desc1} {espressione} {desc2} {branoDaRicercare}";

            XElement root = new("bookmarks",
                new XElement("name", espressione),
                new XElement("description", descrizione));

            Riferimento braniStandard = MainWindow.Testi.ConvertiAStandard(versettiConFrase, versioneSelezionata);
            foreach (byte[] brano in braniStandard.Brani)
            {
                if (brano.Length < 3)
                    continue;

                string nomeVoce = MainWindow.Testi.NormalizzaRiferimento(brano[0], brano[1], brano[2]);
                string riferimentoTesto = string.Join(" ",
                    brano[0].ToString(CultureInfo.InvariantCulture),
                    brano[1].ToString(CultureInfo.InvariantCulture),
                    brano[2].ToString(CultureInfo.InvariantCulture));

                root.Add(new XElement("bookmark",
                    new XElement("name", nomeVoce),
                    new XElement("reference", riferimentoTesto)));
            }

            XDocument doc = new(new XDeclaration("1.0", "utf-8", null), root);
            await File.WriteAllTextAsync(percorsoFile, doc.ToString(), Encoding.UTF8);

            await CreaMenuSegnalibriAsync();
        }

        // Testi.NormalizzaRiferimentoSegnalibro fa segnalibro -> stringa
        private static bool TryParseRiferimento6Byte(string riferimento, out byte[] brano)
        {
            brano = [];
            if (string.IsNullOrWhiteSpace(riferimento))
                return false;

            string[] parti = riferimento.Split(' ', StringSplitOptions.RemoveEmptyEntries);
            if (parti.Length is not (3 or 6))
                return false;

            byte[] valori = new byte[parti.Length];
            for (int i = 0; i < parti.Length; i++)
            {
                if (!byte.TryParse(parti[i], NumberStyles.Integer, CultureInfo.InvariantCulture, out valori[i]))
                    return false;
            }

            brano = valori.Length == 6
                ? valori
                : [valori[0], valori[1], valori[2], valori[0], valori[1], valori[2]];

            return true;
        }

        public static async Task<Riferimento?> RicercaInEditorAsync(string espressione, string versioneSelezionata, string branoDaRicercare = "")
        {
            if (string.IsNullOrEmpty(versioneSelezionata) || string.IsNullOrEmpty(espressione))
            {
                return null;
            }

            string abbVersione = MainWindow.Testi.Info(versioneSelezionata)?.Abbreviazione ?? "";

            if (!String.IsNullOrEmpty(abbVersione))
                abbVersione = " (" + abbVersione + ")";

            string title = espressione + abbVersione;

            Riferimento? versettiConFrase = null;
            try
            {
                versettiConFrase = MainWindow.Testi.Ricerca(espressione, branoDaRicercare, versioneSelezionata);
            }
            catch (SearchParenthesesException)
            {
                MessageBoxLPN.Show(Application.Current.MainWindow, (string)(Application.Current.TryFindResource("RicercaErroreParentesi") ?? "The parentheses in the search expression are not balanced."), (string)(Application.Current.TryFindResource("Errore") ?? "Error"));
            }
            catch (SearchBracketsException)
            {
                MessageBoxLPN.Show(Application.Current.MainWindow, (string)(Application.Current.TryFindResource("RicercaErroreParentesiQuadrate") ?? "The square brackets in the search expression are not balanced."), (string)(Application.Current.TryFindResource("Errore") ?? "Error"));
            }
            catch (SearchSyntaxErrorException ex)
            {
                MessageBoxLPN.Show(Application.Current.MainWindow, String.Format(CultureInfo.InvariantCulture, (string)(Application.Current.TryFindResource("RicercaErroreSintasi") ?? "The syntax of the search expression is incorrect at about character number {0}."), ex.Message), (string)(Application.Current.TryFindResource("Errore") ?? "Error"));
            }

            if (versettiConFrase != null)
            {
                FlowDocument doc = await MainWindow.Testi.FlowDocumentBranoAsync(versettiConFrase, versioneSelezionata);
                doc.Tag = versioneSelezionata;

                Brush fg = (Brush)Application.Current.FindResource("AppForegroundBrush");
                RtfColorTransformer.ApplyThemeToDocument(doc, true, fg, true);

                App.DockingHost.SendFlowDocumentToActiveEditor(doc, title, versioneSelezionata);
            }

            return versettiConFrase;
        }

        private void ExpWordPicker_StateChanged(object sender, RoutedEventArgs e)
        {
            // Read current state
            bool isOpen = expWordPicker.IsExpanded;

            // Save to app settings
            MainWindow.settings.RicercaScegliParolaAperta = isOpen;
        }

        #region Scegli Parola / Radice
        #region Word & Root Helper Data Loading

        private void PopulateWordAndRootLists()
        {
            if (cbVersione.SelectedValue is string selectedVersion)
            {
                // Load words into Tab 1
                lbParole.ItemsSource = MainWindow.Testi.Parole(selectedVersion);

                // Load roots into Tab 2 (Column 1)
                lbRadici.ItemsSource = MainWindow.Testi.Radici(selectedVersion);

                // Clear word-by-root list
                lbParoleRadice.ItemsSource = null;

                bool radici = (MainWindow.Testi.Radici(selectedVersion).Length > 0);
                tabRadici.Visibility = radici ? Visibility.Visible : Visibility.Collapsed;
            }
        }

        #endregion

        #region Prefix Search Logic

        private static void FilterListBoxByPrefix(TextBox filterBox, ListBox listBox)
        {
            string filterText = filterBox.Text.Trim();
            if (listBox.ItemsSource == null) return;
            if (string.IsNullOrEmpty(filterText))
            {
                listBox.SelectedIndex = -1;
                return;
            }

            foreach (object? item in listBox.ItemsSource)
            {
                string itemText = item?.ToString() ?? "";
                if (itemText.StartsWith(filterText, StringComparison.CurrentCultureIgnoreCase))
                {
                    listBox.SelectedItem = item;
                    listBox.ScrollIntoView(item);
                    break;
                }
            }
        }

        private void TbFiltroParole_TextChanged(object sender, TextChangedEventArgs e)
            => FilterListBoxByPrefix(tbFiltroParole, lbParole);

        private void TbFiltroRadici_TextChanged(object sender, TextChangedEventArgs e)
            => FilterListBoxByPrefix(tbFiltroRadici, lbRadici);

        private void TbFiltroParoleRadice_TextChanged(object sender, TextChangedEventArgs e)
            => FilterListBoxByPrefix(tbFiltroParoleRadice, lbParoleRadice);

        #endregion

        #region Selection Changed Handlers

        private void LbParole_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (cbVersione.SelectedValue is string selectedVersion)
            {
                bool hasSelection = lbParole.SelectedItem != null;
                btnAggiungiParola.IsEnabled = hasSelection;

                if (hasSelection)
                {
                    string selectedWord = lbParole.SelectedItem?.ToString() ?? "";
                    lblOccorrenzeParola.Text = $"{Application.Current.TryFindResource("RicercaOccorrenze") ?? "Appearances:"} {MainWindow.Testi.NumeroVolteParola(selectedWord, selectedVersion)}";
                    lblRadiceParola.Text = $"{Application.Current.TryFindResource("RicercaRadice") ?? "Root:"} {MainWindow.Testi.RadiceDiParola(selectedWord, selectedVersion)}";
                }
                else
                {
                    lblOccorrenzeParola.Text = (string)(Application.Current.TryFindResource("RicercaOccorrenze") ?? "Appearances") + " -";
                    lblRadiceParola.Text = (string)(Application.Current.TryFindResource("RicercaRadice") ?? "Root") + " -";
                }
            }
        }

        private void LbRadici_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (cbVersione.SelectedValue is string selectedVersion)
            {
                lbParoleRadice.ItemsSource = null;

                bool hasSelection = lbRadici.SelectedItem != null;
                btnAggiungiRadice.IsEnabled = hasSelection;

                if (hasSelection)
                {
                    string selectedRoot = lbRadici.SelectedItem?.ToString() ?? "";
                    lblOccorrenzeRadice.Text = $"{Application.Current.TryFindResource("RicercaOccorrenze") ?? "Appearances:"} {MainWindow.Testi.NumeroVolteRadice(selectedRoot, selectedVersion)}";
                    lblParoleConRadiceHeader.Text = $"{Application.Current.TryFindResource("RicercaParoleConRadice") ?? "Words with Root:"} {MainWindow.Testi.ParoleDiRadice(selectedRoot, selectedVersion).Count}";

                    lbParoleRadice.ItemsSource = MainWindow.Testi.ParoleDiRadice(selectedRoot, selectedVersion);
                    if (lbParoleRadice.Items.Count > 0)
                        lbParoleRadice.SelectedIndex = 0;
                }
                else
                {
                    lblOccorrenzeRadice.Text = (string)(Application.Current.TryFindResource("RicercaOccorrenze") ?? "Appearances") + " -";
                    lbParoleRadice.ItemsSource = null;
                }
            }
        }

        private void LbParoleRadice_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (cbVersione.SelectedValue is string selectedVersion)
            {
                bool hasSelection = lbParoleRadice.SelectedItem != null;
                btnAggiungiParolaRadice.IsEnabled = hasSelection;

                if (hasSelection)
                {
                    string selectedWord = lbParoleRadice.SelectedItem?.ToString() ?? "";
                    lblOccorrenzeParolaRadice.Text = $"{Application.Current.TryFindResource("RicercaOccorrenze") ?? "Appearances:"} {MainWindow.Testi.NumeroVolteParola(selectedWord, selectedVersion)}";
                }
                else
                {
                    lblOccorrenzeParolaRadice.Text = (string)(Application.Current.TryFindResource("RicercaOccorrenze") ?? "Appearances") + " -"; ;
                }
            }
        }

        #endregion

        #region Add to Expression Logic

        private void AppendToExpression(string? parola)
        {
            if (string.IsNullOrWhiteSpace(parola)) return;

            if (parola.IndexOfAny(['0', '1', '2', '3', '4', '5', '6', '7', '8', '9']) >= 0 && parola.IndexOfAny(['<', '>']) == -1)
                parola = "<" + parola + ">";

            if (string.IsNullOrWhiteSpace(tbEspressione.Text))
            {
                tbEspressione.Text = parola;
            }
            else
            {
                char c = tbEspressione.Text[^1];
                if (c != ' ' && c != '(' && c != '[' && c != '/' && c != '\\' && c != '~' && c != '^')
                    tbEspressione.Text += " ";
                tbEspressione.Text += parola;
            }

            RicercaPulsanteStato();
            tbEspressione.Focus();
            tbEspressione.CaretIndex = tbEspressione.Text.Length;
        }

        private void BtnAggiungiParola_Click(object sender, RoutedEventArgs e)
        {
            if (lbParole.SelectedItem != null)
                AppendToExpression(lbParole.SelectedItem.ToString());
        }

        private void BtnAggiungiRadice_Click(object sender, RoutedEventArgs e)
        {
            if (lbRadici.SelectedItem != null)
                AppendToExpression(lbRadici.SelectedItem.ToString());
        }

        private void BtnAggiungiParolaRadice_Click(object sender, RoutedEventArgs e)
        {
            if (lbParoleRadice.SelectedItem != null)
                AppendToExpression(lbParoleRadice.SelectedItem.ToString());
        }

        private void LbParole_MouseDoubleClick(object sender, MouseButtonEventArgs e)
        {
            // Verify the click originated from an actual ListBoxItem (and not a scrollbar/empty area)
            if (e.OriginalSource is DependencyObject source &&
                ItemsControl.ContainerFromElement(lbParole, source) is ListBoxItem)
            {
                BtnAggiungiParola_Click(sender, e);
            }
        }

        private void LbRadici_MouseDoubleClick(object sender, MouseButtonEventArgs e)
        {
            // Verify the click originated from an actual ListBoxItem (and not a scrollbar/empty area)
            if (e.OriginalSource is DependencyObject source &&
                ItemsControl.ContainerFromElement(lbRadici, source) is ListBoxItem)
            {
                BtnAggiungiRadice_Click(sender, e);
            }
        }

        private void LbParoleRadice_MouseDoubleClick(object sender, MouseButtonEventArgs e)
        {
            // Verify the click originated from an actual ListBoxItem (and not a scrollbar/empty area)
            if (e.OriginalSource is DependencyObject source &&
                ItemsControl.ContainerFromElement(lbParoleRadice, source) is ListBoxItem)
            {
                BtnAggiungiParolaRadice_Click(sender, e);
            }
        }

        #endregion

        #endregion
    }
}
