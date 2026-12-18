using LaParola.Dialogs;
using LaParola.Services;
using LaParola.Utilities;
using Microsoft.Win32;
using System.Globalization;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Text;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using System.Xml.Linq;

namespace LaParola.ToolViews
{
    // TODO2 drag and drop - it was in version 7 - in Help, How do Use Bookmarks, how to modify
    // TODO2 controlli per i segnalibri nella finestra View - in Help, How do Use Bookmarks
    // TODO2 right click to add bookmark - in Help, How do Use Bookmarks

    /// <summary>
    /// Interaction logic for SegnalibriToolView.xaml
    /// </summary>
    public partial class SegnalibriToolView : UserControl
    {
        private static MainWindow Genitore => (MainWindow)Application.Current.MainWindow;
        private static readonly HttpClient _httpClient = new();

        public SegnalibriToolView()
        {
            InitializeComponent();
            AggiornaListaSegnalibri();

            // all'inizio, niente selezionato
            AggiungiPulsante.IsEnabled = false;
            ApriPulsante.IsEnabled = false;
            MostraPulsante.IsEnabled = false;
            ModificaPulsante.IsEnabled = false;
            CancellaPulsante.IsEnabled = false;
            SalvaRamoPulsante.IsEnabled = false;

            _httpClient.DefaultRequestHeaders.UserAgent.TryParseAdd("LaParola/1.0");
        }

        private void HelpFlyout_OnHelpClicked(object sender, RoutedEventArgs e)
        {
            MainWindow.MostraGuida((string)(Application.Current.TryFindResource("SegnalibriModificaTitoloPerAiuto") ?? "Bookmarks"));
        }

        private void TreeViewSegnalibri_SelectedItemChanged(object sender, RoutedPropertyChangedEventArgs<object> e)
        {
            if (TreeViewSegnalibri.SelectedItem is not TreeViewItem selectedItem)
            {
                AggiungiPulsante.IsEnabled = false;
                ApriPulsante.IsEnabled = false;
                MostraPulsante.IsEnabled = false;
                ModificaPulsante.IsEnabled = false;
                CancellaPulsante.IsEnabled = false;
                SalvaRamoPulsante.IsEnabled = false;

                EtichettaDescrizione.Visibility = Visibility.Visible;
                EtichettaRiferimento.Visibility = Visibility.Collapsed;
                TextBoxDescrizioneRiferimento.Text = string.Empty;
                return;
            }

            bool isBelowTopLevel = selectedItem.Parent is TreeViewItem;
            bool isLeaf = selectedItem.Items.Count == 0 && isBelowTopLevel;

            AggiungiPulsante.IsEnabled = true;
            ApriPulsante.IsEnabled = isBelowTopLevel;
            MostraPulsante.IsEnabled = true;
            ModificaPulsante.IsEnabled = true;
            CancellaPulsante.IsEnabled = true;
            SalvaRamoPulsante.IsEnabled = true;

            if (isLeaf)
            {
                EtichettaDescrizione.Visibility = Visibility.Collapsed;
                EtichettaRiferimento.Visibility = Visibility.Visible;

                TextBoxDescrizioneRiferimento.Text = selectedItem.Tag is string tag && !string.IsNullOrWhiteSpace(tag)
                    ? MainWindow.Testi.NormalizzaRiferimentoSegnalibro(tag)
                    : string.Empty;
            }
            else
            {
                EtichettaDescrizione.Visibility = Visibility.Visible;
                EtichettaRiferimento.Visibility = Visibility.Collapsed;

                TextBoxDescrizioneRiferimento.Text = selectedItem.ToolTip as string ?? string.Empty;
            }
        }

        private void TreeViewSegnalibri_MouseDoubleClick(object sender, MouseButtonEventArgs e)
        {
            if (e.ChangedButton != MouseButton.Left)
                return;

            ApriSegnalibro();
        }

        private void ApriSegnalibro()
        {
            if (TreeViewSegnalibri.SelectedItem is not TreeViewItem selectedItem)
                return;

            bool isBelowTopLevel = selectedItem.Parent is TreeViewItem;
            if (!isBelowTopLevel || selectedItem.Tag is not string riferimento || string.IsNullOrWhiteSpace(riferimento))
                return;

            MainWindow.SegnalibroClick(riferimento);
        }

        private void TextBoxDescrizioneRiferimento_TextChanged(object sender, TextChangedEventArgs e)
        {
            SaveDescriptionOrReferenceToSelectedItem();
        }

        private void TextBoxDescrizioneRiferimento_LostFocus(object sender, RoutedEventArgs e)
        {
            SaveDescriptionOrReferenceToSelectedItem();
        }

        private void SaveDescriptionOrReferenceToSelectedItem()
        {
            if (TreeViewSegnalibri.SelectedItem is not TreeViewItem selectedItem)
                return;

            bool isTopLevel = selectedItem.Parent is not TreeViewItem;
            bool isLeaf = selectedItem.Items.Count == 0 && !isTopLevel;

            if (!isLeaf)
            {
                selectedItem.ToolTip = TextBoxDescrizioneRiferimento.Text;
            }
            else
            {
                Riferimento riferimento = MainWindow.Testi.ConvertiRiferimento(TextBoxDescrizioneRiferimento.Text);
                List<string> braniFormattati = [];

                foreach (byte[] brano in riferimento.Brani)
                {
                    braniFormattati.Add(string.Join(" ",
                        brano[0].ToString(CultureInfo.InvariantCulture),
                        brano[1].ToString(CultureInfo.InvariantCulture),
                        brano[2].ToString(CultureInfo.InvariantCulture),
                        brano[3].ToString(CultureInfo.InvariantCulture),
                        brano[4].ToString(CultureInfo.InvariantCulture),
                        brano[5].ToString(CultureInfo.InvariantCulture)));
                }

                selectedItem.Tag = string.Join(";", braniFormattati);
            }
        }

        private void ApriPulsante_Click(object sender, RoutedEventArgs e)
        {
            ApriSegnalibro();
        }

        private async void MostraPulsante_Click(object sender, RoutedEventArgs e)
        {
            if (TreeViewSegnalibri.SelectedItem is not TreeViewItem selectedItem)
                return;

            Riferimento riferimentoConBrani = new();
            riferimentoConBrani.AggiungiBraniDaRiferimento(RiferimentiDeiNodi(selectedItem));

            if (riferimentoConBrani.Count == 0)
                return;

            MostraPulsante.IsEnabled = false;
            try
            {
                string versioneSelezionata = MainWindow.VersionePerRiferimento(riferimentoConBrani);
                string abbVersione = MainWindow.Testi.Info(versioneSelezionata)?.Abbreviazione ?? string.Empty;

                string suffissoVersione = string.IsNullOrEmpty(abbVersione)
                    ? string.Empty
                    : $" ({abbVersione})";

                string titoloVoce = OttieniTestoHeader(selectedItem);
                string title = $"{titoloVoce}{suffissoVersione}";

                FlowDocument doc = await MainWindow.Testi.FlowDocumentBranoAsync(riferimentoConBrani, versioneSelezionata);
                doc.Tag = versioneSelezionata;

                if (Application.Current.TryFindResource("AppForegroundBrush") is Brush fg)
                {
                    RtfColorTransformer.ApplyThemeToDocument(doc, true, fg, true);
                }

                App.DockingHost.SendFlowDocumentToActiveEditor(doc, title, versioneSelezionata);
            }
            finally
            {
                MostraPulsante.IsEnabled = true;
            }
        }

        private static Riferimento RiferimentiDeiNodi(TreeViewItem nodo)
        {
            Riferimento riferimentoConBrani = new();

            if (nodo.Tag is string tagTesto && !string.IsNullOrWhiteSpace(tagTesto))
            {
                string[] riferimenti = tagTesto.Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
                foreach (string riferimento in riferimenti)
                {
                    string[] parti = riferimento.Split(' ', StringSplitOptions.RemoveEmptyEntries);

                    if (parti.Length >= 6 &&
                        TryParseByte(parti[0], out byte b0) &&
                        TryParseByte(parti[1], out byte b1) &&
                        TryParseByte(parti[2], out byte b2) &&
                        TryParseByte(parti[3], out byte b3) &&
                        TryParseByte(parti[4], out byte b4) &&
                        TryParseByte(parti[5], out byte b5))
                    {
                        riferimentoConBrani.AggiungiBrano([b0, b1, b2, b3, b4, b5]);
                    }
                    else if (parti.Length >= 3 &&
                             TryParseByte(parti[0], out byte s0) &&
                             TryParseByte(parti[1], out byte s1) &&
                             TryParseByte(parti[2], out byte s2))
                    {
                        riferimentoConBrani.AggiungiBrano([s0, s1, s2, s0, s1, s2]);
                    }
                }
            }

            foreach (TreeViewItem sottoNodo in nodo.Items.OfType<TreeViewItem>())
            {
                riferimentoConBrani.AggiungiBraniDaRiferimento(RiferimentiDeiNodi(sottoNodo));
            }

            return riferimentoConBrani;
        }

        private static bool TryParseByte(string value, out byte result) =>
            byte.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out result);

        private static string OttieniTestoHeader(TreeViewItem item) =>
            item.Header switch
            {
                string s => s,
                TextBox tb => tb.Text,
                TextBlock tbl => tbl.Text,
                _ => item.Header?.ToString() ?? string.Empty
            };

        private void AggiungiPulsante_Click(object sender, RoutedEventArgs e)
        {
            if (TreeViewSegnalibri.SelectedItem is not TreeViewItem selectedItem)
                return;

            string nomeNuovo = Application.Current.TryFindResource("SegnalibriModificaAggiungiNuovo") as string
                ?? "New Bookmark";

            TreeViewItem nuovoItem = new()
            {
                Header = nomeNuovo,
                Tag = string.Empty
            };

            if (selectedItem.Parent is TreeViewItem parentItem)
            {
                int index = parentItem.Items.IndexOf(selectedItem);
                int insertIndex = index >= 0 ? index + 1 : parentItem.Items.Count;
                parentItem.Items.Insert(insertIndex, nuovoItem);
                parentItem.IsExpanded = true;
            }
            else
            {
                int index = TreeViewSegnalibri.Items.IndexOf(selectedItem);
                int insertIndex = index >= 0 ? index + 1 : TreeViewSegnalibri.Items.Count;
                TreeViewSegnalibri.Items.Insert(insertIndex, nuovoItem);
            }

            nuovoItem.IsSelected = true;
            AvviaModificaInline(nuovoItem);
        }

        private void AvviaModificaInline(TreeViewItem targetItem)
        {
            if (targetItem.Header is TextBox)
                return; // Already editing

            string testoOriginale = targetItem.Header switch
            {
                string s => s,
                TextBlock tb => tb.Text,
                _ => targetItem.Header?.ToString() ?? string.Empty
            };

            TextBox editBox = new()
            {
                Text = testoOriginale,
                MinWidth = 120,
                Padding = new Thickness(2, 0, 2, 0)
            };

            Window? hostWindow = Window.GetWindow(this);
            bool completed = false;

            void CleanupListeners()
            {
                hostWindow?.PreviewMouseDown -= OnWindowPreviewMouseDown;
            }

            void CommitEdit()
            {
                if (completed)
                    return;

                completed = true;
                CleanupListeners();

                string nuovoTesto = string.IsNullOrWhiteSpace(editBox.Text) ? testoOriginale : editBox.Text.Trim();
                targetItem.Header = nuovoTesto;
                targetItem.IsSelected = true;
            }

            void CancelEdit()
            {
                if (completed)
                    return;

                completed = true;
                CleanupListeners();

                targetItem.Header = testoOriginale;
                targetItem.IsSelected = true;
            }

            void OnWindowPreviewMouseDown(object _, MouseButtonEventArgs args)
            {
                // Ignore clicks inside editBox itself; commit on any click outside it
                if (args.OriginalSource is not DependencyObject source || !IsDescendantOf(source, editBox))
                {
                    CommitEdit();
                }
            }

            editBox.KeyDown += (_, args) =>
            {
                if (args.Key == Key.Enter)
                {
                    args.Handled = true;
                    CommitEdit();
                }
                else if (args.Key == Key.Escape)
                {
                    args.Handled = true;
                    CancelEdit();
                }
            };

            editBox.LostFocus += (_, _) => CommitEdit();

            hostWindow?.PreviewMouseDown += OnWindowPreviewMouseDown;

            targetItem.Header = editBox;

            editBox.Dispatcher.BeginInvoke(DispatcherPriority.Input, () =>
            {
                editBox.Focus();
                Keyboard.Focus(editBox);
                editBox.SelectAll();
                editBox.CaretIndex = editBox.Text.Length;
            });
        }

        private void ModificaPulsante_Click(object sender, RoutedEventArgs e)
        {
            if (TreeViewSegnalibri.SelectedItem is not TreeViewItem selectedItem)
                return;

            AvviaModificaInline(selectedItem);
        }

        private static bool IsDescendantOf(DependencyObject current, DependencyObject target)
        {
            DependencyObject? node = current;
            while (node is not null)
            {
                if (ReferenceEquals(node, target))
                    return true;

                node = VisualTreeHelper.GetParent(node) ?? LogicalTreeHelper.GetParent(node);
            }

            return false;
        }

        private async void CancellaPulsante_Click(object sender, RoutedEventArgs e)
        {
            if (TreeViewSegnalibri.SelectedItem is not TreeViewItem selectedItem)
                return;

            bool isChildBookmark = selectedItem.Parent is TreeViewItem;

            if (!isChildBookmark)
            {
                string messaggio = Application.Current.TryFindResource("SegnalibriModificaCancellaConferma") as string ?? "Are you sure you want to delete these bookmarks?";
                string titolo = Application.Current.TryFindResource("Conferma") as string ?? "Confirm";
                MessageBoxResult result =
                    MessageBoxLPN.Show(
                    Window.GetWindow(this),
                    messaggio,
                    titolo, MessageBoxButton.YesNo);

                if (result != MessageBoxResult.Yes)
                    return;

                string nomeLista = selectedItem.Header switch
                {
                    string s => s,
                    TextBlock tb => tb.Text,
                    _ => selectedItem.Header?.ToString() ?? string.Empty
                };

                string[] tagInfo = (selectedItem.Tag as string ?? string.Empty)
                    .Split('|', StringSplitOptions.RemoveEmptyEntries);

                string nomeFile = tagInfo.Length >= 1 && !string.IsNullOrWhiteSpace(tagInfo[0])
                    ? tagInfo[0]
                    : Path.Combine(
                        SettingsService.CartellaDati,
                        "Segnalibri",
                        $"{nomeLista}.xml");

                try
                {
                    if (File.Exists(nomeFile))
                        File.Delete(nomeFile);
                }
                catch { }
                TreeViewSegnalibri.Items.Remove(selectedItem);
                await RinnovaTutteListeDiSegnalibri();

                if (TreeViewSegnalibri.Items.OfType<TreeViewItem>().FirstOrDefault() is { } firstList)
                    firstList.IsSelected = true;
            }
            else if (selectedItem.Parent is TreeViewItem parentList)
            {
                int index = parentList.Items.IndexOf(selectedItem);
                parentList.Items.Remove(selectedItem);

                TreeViewItem? nextSelection;
                if (parentList.Items.Count > 0)
                {
                    int nextIndex = Math.Clamp(index, 0, parentList.Items.Count - 1);
                    nextSelection = parentList.Items[nextIndex] as TreeViewItem;
                }
                else
                {
                    nextSelection = parentList;
                }

                nextSelection?.IsSelected = true;
            }

            TreeViewSegnalibri.Focus();
            Keyboard.Focus(TreeViewSegnalibri);
        }

        private static async Task RinnovaTutteListeDiSegnalibri()
        {
            await AggiornaInterfaccia.CreaMenuSegnalibriAsync();
        }

        private void SalvaRamoPulsante_Click(object sender, RoutedEventArgs e)
        {
            SalvaRamo(true);
        }

        private async void SalvaRamo(bool chiediConferma)
        {
            if (TreeViewSegnalibri.SelectedItem is not TreeViewItem selectedItem)
                return;

            TreeViewItem nodoGenitore = selectedItem;
            while (nodoGenitore.Parent is TreeViewItem parentItem)
            {
                nodoGenitore = parentItem;
            }

            string nomeLista = OttieniTestoHeader(nodoGenitore);
            string[] tagInfo = (nodoGenitore.Tag as string ?? string.Empty)
                .Split('|', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

            string cartellaSegnalibri = Path.Combine(
                SettingsService.CartellaDati,
                "Segnalibri");

            string nomeFile = tagInfo.Length >= 1 && !string.IsNullOrWhiteSpace(tagInfo[0])
                ? tagInfo[0]
                : Path.Combine(cartellaSegnalibri, $"{nomeLista}.xml");

            Window? owner = Window.GetWindow(this);

            if (File.Exists(nomeFile) && chiediConferma)
            {
                string messaggio = Application.Current.TryFindResource("SegnalibriModificaSalvaConferma") as string
                    ?? "Do you want to overwrite the existing file of bookmarks?";
                string titolo = Application.Current.TryFindResource("Conferma") as string
                    ?? "Confirm";

                MessageBoxResult result = MessageBoxLPN.Show(
                    owner,
                    messaggio,
                    titolo,
                    MessageBoxButton.YesNo);

                if (result != MessageBoxResult.Yes)
                    return;
            }

            try
            {
                string? directoryPath = Path.GetDirectoryName(nomeFile);
                if (!string.IsNullOrWhiteSpace(directoryPath))
                {
                    Directory.CreateDirectory(directoryPath);
                }

                XElement root = new("bookmarks",
                    new XElement("name", nomeLista));

                string descrizione = nodoGenitore.ToolTip as string ?? nodoGenitore.ToolTip?.ToString() ?? string.Empty;
                if (!string.IsNullOrWhiteSpace(descrizione))
                {
                    root.Add(new XElement("description", descrizione));
                }

                foreach (TreeViewItem sottoNodo in nodoGenitore.Items.OfType<TreeViewItem>())
                {
                    root.Add(CreaElementoSegnalibro(sottoNodo));
                }

                XDocument doc = new(new XDeclaration("1.0", "utf-8", null), root);
                await File.WriteAllTextAsync(nomeFile, doc.ToString(), Encoding.UTF8);

                await RinnovaTutteListeDiSegnalibri();
            }
            catch (Exception ex)
            {
                string titoloErrore = Application.Current.TryFindResource("Errore") as string
                    ?? "Error";
                MessageBoxLPN.Show(owner ?? Application.Current.MainWindow, ex.Message, titoloErrore);
            }
        }

        private static XElement CreaElementoSegnalibro(TreeViewItem nodo)
        {
            XElement elemento = new("bookmark",
                new XElement("name", OttieniTestoHeader(nodo)));

            string riferimento = nodo.Tag as string ?? nodo.Tag?.ToString() ?? string.Empty;
            if (!string.IsNullOrWhiteSpace(riferimento))
            {
                elemento.Add(new XElement("reference", riferimento));
            }

            foreach (TreeViewItem sottoNodo in nodo.Items.OfType<TreeViewItem>())
            {
                elemento.Add(CreaElementoSegnalibro(sottoNodo));
            }

            return elemento;
        }

        private void ImportaPulsante_Click(object sender, RoutedEventArgs e)
        {
            if (ImportaPulsante.ContextMenu is ContextMenu menu)
            {
                menu.PlacementTarget = ImportaPulsante;
                menu.IsOpen = true;
            }
        }

        private async void ImportaFile_Click(object sender, RoutedEventArgs e)
        {
            OpenFileDialog dialog = new()
            {
                Filter = Application.Current.TryFindResource("SegnalibriModificaImportaFileFiltro") as string ?? "All files (*.*)|*.*",
            };

            Window? owner = Window.GetWindow(this);
            bool? result = owner is not null ? dialog.ShowDialog(owner) : dialog.ShowDialog();

            if (result != true || string.IsNullOrWhiteSpace(dialog.FileName))
                return;

            try
            {
                string contenuto = await File.ReadAllTextAsync(dialog.FileName);
                ImportaRiferimento(MainWindow.Testi.ConvertiRiferimenti(contenuto));
            }
            catch (Exception ex)
            {
                string titoloErrore = Application.Current.TryFindResource("Errore") as string ?? "Error";
                MessageBoxLPN.Show(owner ?? Application.Current.MainWindow, ex.Message, titoloErrore);
            }
        }

        private async void ImportaInternet_Click(object sender, RoutedEventArgs e)
        {
            Window? owner = Window.GetWindow(this);
            InputDialog dialog = new(
                prompt: (string)(Application.Current.TryFindResource("SegnalibriModificaImportaInternetDomanda") ?? "Enter the page address (URL):"),
                windowTitle: (string)(Application.Current.TryFindResource("SegnalibriModificaImportaInternetTitolo") ?? "Import from Internet"),
                suggestion: "https://"
            )
            {
                Owner = owner
            };

            string url = "";
            if (dialog.ShowDialog() == true)
            {
                url = dialog.InputText.Trim();
            }

            url = url.Trim();
            if (string.IsNullOrWhiteSpace(url))
                return;

            if (!url.Contains("://", StringComparison.Ordinal))
                url = "https://" + url;

            if (!Uri.TryCreate(url, UriKind.Absolute, out Uri? uri) ||
                (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps))
            {
                string msgInvalidUrl = Application.Current.TryFindResource("SegnalibriModificaImportaInternetUrlNonValido") as string
                    ?? "The entered URL is not valid.";
                string errTitle = Application.Current.TryFindResource("Errore") as string
                    ?? "Error";
                MessageBoxLPN.Show(owner ?? Application.Current.MainWindow, msgInvalidUrl, errTitle);
                return;
            }

            try
            {
                string html = await _httpClient.GetStringAsync(uri);
                string testoPulito = EstraiTestoDaHtml(html);

                ImportaRiferimento(MainWindow.Testi.ConvertiRiferimenti(testoPulito));
            }
            catch (Exception ex)
            {
                string errTitle = Application.Current.TryFindResource("Errore") as string
                    ?? "Error";
                MessageBoxLPN.Show(owner ?? Application.Current.MainWindow, ex.Message, errTitle);
            }
        }

        private static string EstraiTestoDaHtml(string html)
        {
            if (string.IsNullOrWhiteSpace(html))
                return string.Empty;

            // Remove script/style blocks first so code/CSS isn't left as plain text
            string senzaScriptStyle = RegExSenzaScriptStyle().Replace(html, " ");

            // Replace remaining <...> tags with a space so adjacent words/verses don't fuse
            string senzaTag = RegExSenzaTag().Replace(senzaScriptStyle, " ");

            return WebUtility.HtmlDecode(senzaTag);
        }

        private void ImportaClipboard_Click(object sender, RoutedEventArgs e)
        {
            string clipboard = "";
            try
            {
                if (System.Windows.Clipboard.ContainsText())
                {
                    clipboard = System.Windows.Clipboard.GetText();
                }
            }
            catch
            {
                // Clipboard can briefly be locked by another process; ignore and fall through
            }

            ImportaRiferimento(MainWindow.Testi.ConvertiRiferimenti(clipboard));
        }

        private void ImportaRiferimento(Riferimento riferimento)
        {
            if (riferimento.Count == 0)
            {
                MessageBoxLPN.Show(Application.Current.MainWindow,
                    (string)(Application.Current.TryFindResource("SegnalibriModificaImportaNoRiferimento") ?? "No Bible reference was found."),
                    (string)(Application.Current.TryFindResource("Errore") ?? "Error"));

                return;
            }

            string nomeLista = Application.Current.TryFindResource("SegnalibriModificaImportaNome") as string ?? "Imported Bookmarks";
            TreeViewItem nodo = new()
            {
                Header = nomeLista,
                Tag = string.Empty,
                IsExpanded = true
            };

            foreach (byte[] brano in riferimento.Brani)
            {
                string headerRiferimento = MainWindow.Testi.NormalizzaRiferimento(
                        brano[0], brano[1], brano[2], brano[3], brano[4], brano[5]);

                string tagRiferimento = string.Join(" ",
                    brano[0].ToString(CultureInfo.InvariantCulture),
                    brano[1].ToString(CultureInfo.InvariantCulture),
                    brano[2].ToString(CultureInfo.InvariantCulture),
                    brano[3].ToString(CultureInfo.InvariantCulture),
                    brano[4].ToString(CultureInfo.InvariantCulture),
                    brano[5].ToString(CultureInfo.InvariantCulture));

                TreeViewItem sottoNodo = new()
                {
                    Header = headerRiferimento,
                    Tag = tagRiferimento
                };

                nodo.Items.Add(sottoNodo);
            }

            TreeViewSegnalibri.Items.Add(nodo);
            nodo.IsSelected = true;
        }

        public void AggiornaListaSegnalibri()
        {
            TreeViewSegnalibri.Items.Clear();

            int numeroFileSegnalibri = Genitore.MenuVisualizzaSegnalibro.Items.Count;
            int endIndex = numeroFileSegnalibri - 2; // Exclude trailing items like "Modifica"

            for (int i = 4; i < endIndex; ++i) // Skip "Segnalibri veloci", "Capitoli", etc.
            {
                if (Genitore.MenuVisualizzaSegnalibro.Items[i] is MenuItem mi)
                {
                    TreeViewItem nodo = new()
                    {
                        Header = mi.Header,
                        Tag = mi.Tag,
                        ToolTip = mi.ToolTip
                    };

                    TreeViewSegnalibri.Items.Add(nodo);
                    AggiungiSottoNodi(nodo, mi);
                }
            }
        }

        private static void AggiungiSottoNodi(TreeViewItem nodo, MenuItem menuVoce)
        {
            foreach (object obj in menuVoce.Items)
            {
                if (obj is MenuItem sottoVoce)
                {
                    TreeViewItem sottoNodo = new()
                    {
                        Header = sottoVoce.Header,
                        Tag = sottoVoce.Tag,
                        ToolTip = sottoVoce.ToolTip
                    };

                    nodo.Items.Add(sottoNodo);
                    AggiungiSottoNodi(sottoNodo, sottoVoce);
                }
            }
        }

        private void AggiungiSegnalibro(TreeViewItem nodo, byte libro, byte capitolo, byte versetto)
        {
            TreeViewItem nodoInserito = new()
            {
                Header = MainWindow.Testi.NormalizzaRiferimento(libro, capitolo, versetto),
                Tag = string.Join(" ",
                    libro.ToString(CultureInfo.InvariantCulture),
                    capitolo.ToString(CultureInfo.InvariantCulture),
                    versetto.ToString(CultureInfo.InvariantCulture))
            };

            nodo.Items.Add(nodoInserito);
            nodo.IsExpanded = true;
            nodoInserito.IsSelected = true;

            SalvaRamo(false);
        }

        [GeneratedRegex(@"<(?:script|style)\b[^>]*>.*?</(?:script|style)>", RegexOptions.IgnoreCase | RegexOptions.Singleline)]
        private static partial Regex RegExSenzaScriptStyle();
        [GeneratedRegex(@"<[^>]+>")]
        private static partial Regex RegExSenzaTag();
    }
}
