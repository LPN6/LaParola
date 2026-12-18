using AvalonDock.Layout;
using LaParola.Utilities;
using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;

namespace LaParola.DocumentViews;

// TODO2 in v7, c'erano pulsanti per copia e stampa tutti i testi visibili:
/*
 *         private void pulStampa_Click(object sender, EventArgs e)
        {
            genitore.StampaRichText(TuttoIlTesto());
        }
        private void pulCopia_Click(object sender, EventArgs e)
        {
            RichTextBoxEx rtb = TuttoIlTesto();
            rtb.SelectAll();
            rtb.CopiaSenzaTestoNascosto();
        }
        private RichTextBoxEx TuttoIlTesto()
        {
            RichTextBoxEx rtb = new RichTextBoxEx
            {
                Visible = false,
                Parent = this
            };
            for (int i = 0; i < panes.Count; ++i)
            {
                rtb.AggiungiRtf((i == 0 ? Principale.testi.RtfIntestazione() + @"\b " : Principale.testi.RtfIntestazione() + @"\par\b ") + info.nomiColonne[i] + @"\b0\par}");
                rtb.AggiungiRtf(panes[i].ControlloRichText.Rtf);
            }
            return rtb;
        }

 */

public partial class BraniParalleliDocumentView : UserControl, INotifyPropertyChanged
{
    private readonly int _paneCount;
    public LayoutDocument? ParentDocument { get; set; }

    // Internal array to hold the RichTextBoxEx controls for each pane
    private readonly RichTextBoxEx[]? _paneEditors;
    private readonly TextBlock[]? _paneHeaders;
    private readonly Button[]? _paneDown;
    private readonly Button[]? _paneUp;
    private readonly InfoBraniParalleli _infoBraniParalleli;
    private static bool inInit = true;

    public event PropertyChangedEventHandler? PropertyChanged;
    private void OnPropertyChanged([CallerMemberName] string? name = null) =>
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));

    public BraniParalleliDocumentView(InfoBraniParalleli infoBraniParalleli, int nBranoParallelo = -1)
    {
        _infoBraniParalleli = infoBraniParalleli;
        _paneCount = _infoBraniParalleli.nomiColonne.Count;
        _paneEditors = new RichTextBoxEx[_paneCount];
        _paneHeaders = new TextBlock[_paneCount];
        _paneDown = new Button[_paneCount];
        _paneUp = new Button[_paneCount];

        InitializeComponent();
        InitializeTranslations();
        BuildPanesLayout();

        foreach (InfoBranoParallelo ibp in infoBraniParalleli.braniParalleli)
        {
            CbPassages.Items.Add(ibp.titolo);
        }
        if (CbPassages.Items.Count > 0)
        {
            if (nBranoParallelo > -1 && nBranoParallelo < CbPassages.Items.Count)
                CbPassages.SelectedIndex = nBranoParallelo;
            else
                CbPassages.SelectedIndex = 0;
        }

        inInit = false;

        AggiornaTesti();
    }

    private void HelpFlyout_OnHelpClicked(object sender, RoutedEventArgs e)
    {
        MainWindow.MostraGuida((string)(Application.Current.TryFindResource("BraniParalleliTitolo") ?? "Parallel Passages"));
    }

    private void InitializeTranslations()
    {
        // Populate versions ComboBox
        foreach (string version in MainWindow.Testi.NomiVersioni(TestoTipi.Bibbia))
        {
            CbVersions.Items.Add(version);
        }

        if (CbVersions.Items.Contains(MainWindow.settings.BraniParalleliBibbia))
            CbVersions.SelectedItem = MainWindow.settings.BraniParalleliBibbia;
        else if (CbVersions.Items.Contains(MainWindow.settings.BibbiaPreferita1))
            CbVersions.SelectedItem = MainWindow.settings.BibbiaPreferita1;
        else if (CbVersions.Items.Contains(MainWindow.settings.BibbiaPreferita2))
            CbVersions.SelectedItem = MainWindow.settings.BibbiaPreferita2;
        else if (CbVersions.Items.Contains(MainWindow.settings.BibbiaPreferita3))
            CbVersions.SelectedItem = MainWindow.settings.BibbiaPreferita3;
        else if (CbVersions.Items.Count > 0)
            CbVersions.SelectedIndex = 0;
    }

    private void BuildPanesLayout()
    {
        PanesGrid.ColumnDefinitions.Clear();
        PanesGrid.Children.Clear();

        for (int i = 0; i < _paneCount; i++)
        {
            // Add Column for the Pane
            PanesGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            // Create Pane container Grid (Header row + Content row)
            Grid paneContainer = new();
            paneContainer.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            paneContainer.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });

            // Header Border & Content
            Border headerBorder = new()
            {
                Background = (Brush)Application.Current.FindResource("ControlBackgroundBrush"),
                BorderBrush = (Brush)Application.Current.FindResource("SubtleBorderBrush"),
                BorderThickness = new Thickness(0, 0, 0, 1),
                Padding = new Thickness(6, 4, 6, 4)
            };

            Grid headerGrid = new();
            headerGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            headerGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            TextBlock headerText = new()
            {
                Text = _infoBraniParalleli.nomiColonne[i],
                FontWeight = FontWeights.SemiBold,
                VerticalAlignment = VerticalAlignment.Center
            };
            _paneHeaders![i] = headerText;
            Grid.SetColumn(headerText, 0);
            headerGrid.Children.Add(headerText);

            // Up/Down navigation buttons on the right of the header
            StackPanel btnPanel = new() { Orientation = Orientation.Horizontal };

            Button btnUp = new()
            {
                Width = 32,
                Height = 28,
                Margin = new Thickness(2, 0, 4, 0),
                Tag = i,
                Content = new MahApps.Metro.IconPacks.PackIconMaterial { Kind = MahApps.Metro.IconPacks.PackIconMaterialKind.ChevronUp, Width = 16, Height = 16 },
                ToolTip = new ToolTip
                {
                    Content = new TextBlock
                    {
                        Text = (string)(Application.Current.TryFindResource("BraniParalleliPrecedenteAiuto") ?? "Previous Passage"),
                        TextWrapping = TextWrapping.Wrap,
                        MaxWidth = 300
                    }
                }
            };
            btnUp.Click += BtnScrollUp_Click;
            _paneUp![i] = btnUp;

            Button btnDown = new()
            {
                Width = 32,
                Height = 28,
                Margin = new Thickness(0, 0, 4, 0),
                Tag = i,
                Content = new MahApps.Metro.IconPacks.PackIconMaterial { Kind = MahApps.Metro.IconPacks.PackIconMaterialKind.ChevronDown, Width = 16, Height = 16 },
                ToolTip = new ToolTip
                {
                    Content = new TextBlock
                    {
                        Text = (string)(Application.Current.TryFindResource("BraniParalleliSuccessivoAiuto") ?? "Next Passage"),
                        TextWrapping = TextWrapping.Wrap,
                        MaxWidth = 300
                    }
                }
            };
            btnDown.Click += BtnScrollDown_Click;
            _paneDown![i] = btnDown;

            btnPanel.Children.Add(btnUp);
            btnPanel.Children.Add(btnDown);
            Grid.SetColumn(btnPanel, 1);
            headerGrid.Children.Add(btnPanel);

            headerBorder.Child = headerGrid;
            Grid.SetRow(headerBorder, 0);
            paneContainer.Children.Add(headerBorder);

            // RTF Editor Control
            RichTextBoxEx rtb = new()
            {
                IsReadOnly = true,
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
                Document = new FlowDocument
                {
                    PageWidth = double.NaN,
                    ColumnWidth = double.PositiveInfinity,
                    PagePadding = new Thickness(10)
                }
            };
            _paneEditors![i] = rtb;
            Grid.SetRow(rtb, 1);
            paneContainer.Children.Add(rtb);

            // Add Pane container to main PanesGrid
            Grid.SetColumn(paneContainer, i * 2);
            PanesGrid.Children.Add(paneContainer);

            // Add GridSplitter between panes (except after the last pane)
            if (i < _paneCount - 1)
            {
                PanesGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
                GridSplitter splitter = new()
                {
                    Width = 4,
                    HorizontalAlignment = HorizontalAlignment.Center,
                    VerticalAlignment = VerticalAlignment.Stretch,
                    Background = (Brush)Application.Current.FindResource("SubtleBorderBrush")
                };
                Grid.SetColumn(splitter, i * 2 + 1);
                PanesGrid.Children.Add(splitter);
            }
        }
    }

    // Event Handlers for Navigation & Search
    private void BtnPrevPassage_Click(object sender, RoutedEventArgs e)
    {
        if (CbPassages.SelectedIndex > 0)
            CbPassages.SelectedIndex--;
    }

    private void BtnNextPassage_Click(object sender, RoutedEventArgs e)
    {
        if (CbPassages.SelectedIndex < CbPassages.Items.Count - 1)
            CbPassages.SelectedIndex++;
    }

    private void CbPassages_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        BtnPrevPassage.IsEnabled = CbPassages.SelectedIndex > 0;
        BtnNextPassage.IsEnabled = CbPassages.SelectedIndex < CbPassages.Items.Count - 1;
        AggiornaTesti();
    }

    private void CbVersions_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (CbVersions.SelectedItem == null)
            return;
        MainWindow.settings.BraniParalleliBibbia = (string)CbVersions.SelectedItem;
        AggiornaTesti();
    }

    private async void AggiornaTesti()
    {
        int branoAttuale = CbPassages.SelectedIndex;
        if (inInit || CbVersions.Items.Count == 0 || CbVersions.SelectedIndex < 0 || branoAttuale < 0)
            return;

        string testo;
        string nomeVersione = CbVersions.SelectedItem.ToString() ?? "";
        for (int i = 0; i < _paneCount; ++i)
        {
            if (!string.IsNullOrEmpty(_infoBraniParalleli.braniParalleli[branoAttuale].brani[i]) && !string.IsNullOrEmpty(nomeVersione))
            {
                testo = await MainWindow.Testi.TestoBranoAsync(MainWindow.Testi.ConvertiDaStandard(MainWindow.Testi.ConvertiRiferimento(_infoBraniParalleli.braniParalleli[branoAttuale].brani[i]), nomeVersione), nomeVersione);
                _paneDown![i].IsEnabled = true;
                _paneUp![i].IsEnabled = true;
            }
            else
            {
                testo = "";
                _paneDown![i].IsEnabled = false;
                _paneUp![i].IsEnabled = false;
            }

            try
            {
                Funzioni.RtfInRtb(_paneEditors![i], testo);
            }
            catch
            {
                _paneEditors![i].Text = testo;
            }
        }
    }

    private void TxtSearchRef_TextChanged(object sender, TextChangedEventArgs e)
    {
        BtnSearch.IsEnabled = !string.IsNullOrWhiteSpace(TxtSearchRef.Text);
    }

    private void TxtSearchRef_KeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter || e.Key == Key.Return)
        {
            ExecuteSearch();
            e.Handled = true;
        }
    }

    private void BtnSearch_Click(object sender, RoutedEventArgs e)
    {
        ExecuteSearch();
    }

    private void ExecuteSearch()
    {
        string reference = TxtSearchRef.Text.Trim();
        if (string.IsNullOrEmpty(reference)) return;

        Riferimento versettoDaRicercare = MainWindow.Testi.ConvertiRiferimento(reference);
        if (versettoDaRicercare.Count == 0)
        {
            MessageBoxLPN.Show(Window.GetWindow(this),
                (string)(Application.Current.TryFindResource("BraniParalleliRiferimentoNonRiconosciuto") ?? "Bible reference not recognised."),
                (string)(Application.Current.TryFindResource("Errore") ?? "Error"));
            return;
        }
        int branoTrovato = -1;
        for (int i = 0; i < _infoBraniParalleli.braniParalleli.Count; ++i)
        {
            foreach (string riferimento in _infoBraniParalleli.braniParalleli[i].brani)
            {
                if (!string.IsNullOrEmpty(riferimento))
                    if (MainWindow.Testi.ConvertiRiferimento(riferimento).ContieneVersetto(versettoDaRicercare))
                        branoTrovato = i;
            }
            if (branoTrovato >= 0)
                break;
        }

        if (branoTrovato >= 0)
        {
            CbPassages.SelectedIndex = branoTrovato;
        }
        else
        {
            MessageBoxLPN.Show(Window.GetWindow(this),
                (string)(Application.Current.TryFindResource("BraniParalleliRiferimentoNonTrovato") ?? "Bible reference not found in these parallel passages."),
                (string)(Application.Current.TryFindResource("Errore") ?? "Error"));
        }
    }

    private void BtnScrollUp_Click(object sender, RoutedEventArgs e)
    {
        if (sender is Button btn && btn.Tag is int paneIndex)
        {
            UpDown_Click(paneIndex, 1);
        }
    }

    private void BtnScrollDown_Click(object sender, RoutedEventArgs e)
    {
        if (sender is Button btn && btn.Tag is int paneIndex)
        {
            UpDown_Click(paneIndex, -1);
        }
    }

    private void UpDown_Click(int paneIndex, int direzione)
    {
        int branoAttuale = CbPassages.SelectedIndex;
        if (branoAttuale < 0 || branoAttuale >= _infoBraniParalleli.braniParalleli.Count)
            return;

        string riferimentoAttuale = _infoBraniParalleli.braniParalleli[branoAttuale].brani[paneIndex];
        if (string.IsNullOrEmpty(riferimentoAttuale))
            return;
        Riferimento riferimentoAttualeComeRiferimento = MainWindow.Testi.ConvertiRiferimento(riferimentoAttuale);
        int indiceMiglioreTrovato = -1;
        for (int i = 0; i < _infoBraniParalleli.braniParalleli.Count; ++i)
        {
            if (!string.IsNullOrEmpty(_infoBraniParalleli.braniParalleli[i].brani[paneIndex]))
            {
                Riferimento riferimentoDaProvare = MainWindow.Testi.ConvertiRiferimento(_infoBraniParalleli.braniParalleli[i].brani[paneIndex]);
                if (riferimentoAttualeComeRiferimento.Compare(riferimentoAttualeComeRiferimento, riferimentoDaProvare) == direzione)
                {
                    if (indiceMiglioreTrovato == -1 || riferimentoDaProvare.Compare(riferimentoDaProvare, MainWindow.Testi.ConvertiRiferimento(_infoBraniParalleli.braniParalleli[indiceMiglioreTrovato].brani[paneIndex])) == direzione)
                        indiceMiglioreTrovato = i;
                }
            }
        }
        if (indiceMiglioreTrovato >= 0)
            CbPassages.SelectedIndex = indiceMiglioreTrovato;
    }
}