using AvalonDock.Layout;
using LaParola.Dialogs;
using LaParola.DocumentViews;
using LaParola.Models;
using LaParola.Utilities;
using static LaParola.Utilities.Funzioni;
using System.Collections.ObjectModel;
using System.Reflection;
using System.Speech.Synthesis;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace LaParola.ToolViews;

public partial class OptionsToolView : UserControl
{
    // TODO2 - reimposta default settings, help on export/import settings
    // TODO2 - results in same editor window or new
    // TODO2 - References: context in searches

    readonly bool nonSalvare = true;

    public class HighlightColorItem
    {
        public string Name { get; set; } = "";
        public Color Color { get; set; }
        public SolidColorBrush Brush => new(Color);
    }

    public class LibroModel
    {
        public byte Id { get; set; }
        public string Nome { get; set; } = string.Empty;
        public string AbbreviazioneUsata { get; set; } = string.Empty;
        public string AbbreviazioniRiconosciute { get; set; } = string.Empty;
    }
    private readonly ObservableCollection<LibroModel> libriCollection = [];

    public OptionsToolView()
    {
        InitializeComponent();

        ApplicaFontAdEsempio(FontPredefinitoEsempio, "Font");
        ApplicaFontAdEsempio(FontGrecoEsempio, "FontGreco");
        ApplicaFontAdEsempio(FontEbraicoEsempio, "FontEbraico");
        ApplicaFontAdEsempio(FontRicercaEsempio, "FontRicerca");
        ApplicaFontAdEsempio(FontRiferimentoEsempio, "FontRiferimento");

        ThemeSystem.IsChecked = MainWindow.settings.ThemeMode == ThemeState.System;
        ThemeLight.IsChecked = MainWindow.settings.ThemeMode == ThemeState.Light;
        ThemeDark.IsChecked = MainWindow.settings.ThemeMode == ThemeState.Dark;

        TestoVersetti.IsChecked = MainWindow.settings.Formato.TestoVisualizzato == TestoVisualizzato.Versetti;
        TestoParagrafi.IsChecked = MainWindow.settings.Formato.TestoVisualizzato == TestoVisualizzato.Paragrafi;
        TestoNessuno.IsChecked = MainWindow.settings.Formato.TestoVisualizzato == TestoVisualizzato.Nessuno;

        TestoTitoli.IsChecked = MainWindow.settings.Formato.TitoliVisualizzati;

        IpertestoTooltip.IsChecked = MainWindow.settings.IpertestoTooltip;
        IpertestoDizionario.IsChecked = MainWindow.settings.IpertestoDizionario;
        EditorChiudere.IsChecked = MainWindow.settings.EditorChiudere;

        InitializeVoiceSettings();

        switch (MainWindow.settings.Formato.RiferimentoTipo)
        {
            case RiferimentoTipo.Virgola:
                RiferimentiTipoVirgola.IsChecked = true;
                break;
            case RiferimentoTipo.Citazione:
                RiferimentiTipoCitazione.IsChecked = true;
                break;
            default:
                RiferimentiTipoDuePunti.IsChecked = true;
                break;
        }

        switch (MainWindow.settings.Formato.RiferimentoFormato)
        {
            case RiferimentoFormato.Intero:
                RiferimentiFormatoIntero.IsChecked = true;
                break;
            case RiferimentoFormato.Nessuno:
                RiferimentiFormatoNessuno.IsChecked = true;
                break;
            default:
                RiferimentiFormatoAbbreviazione.IsChecked = true;
                break;
        }

        switch (MainWindow.settings.Formato.RiferimentoPosto)
        {
            case RiferimentoPosto.PrimaRigaDiversa:
                RiferimentiPosizionePrimaDiversa.IsChecked = true;
                break;
            case RiferimentoPosto.Dopo:
                RiferimentiPosizioneDopo.IsChecked = true;
                break;
            default:
                RiferimentiPosizionePrimaStessa.IsChecked = true;
                break;
        }

        foreach (FrameworkElement item in LanguageCombo.Items.OfType<FrameworkElement>())
        {
            if (item.Tag?.ToString() == MainWindow.settings?.Lingua)
            {
                LanguageCombo.SelectedItem = item;
                break;
            }
        }
        if (LanguageCombo.SelectedIndex < 0)
        {
            LanguageCombo.SelectedIndex = 0;
        }

        CaricaDataGridLibri();

        List<string> fonts = [.. Fonts.SystemFontFamilies
            .Select(f => f.Source)
            .OrderBy(f => f)];

        InitializeTextsPreferences(); //deve essere fatto dopo che Testi è pronto

        switch (MainWindow.settings?.IntervalloGiorniControlloMessaggi)
        {
            case 0:
                AggiornamentiMessaggiMai.IsChecked = true;
                break;
            case 1:
                AggiornamentiMessaggiGiorno.IsChecked = true;
                break;
            case 7:
                AggiornamentiMessaggiSettimana.IsChecked = true;
                break;
            case 30:
                AggiornamentiMessaggiMese.IsChecked = true;
                break;
            default:
                AggiornamentiMessaggiGiorno.IsChecked = true;
                break;
        }
        switch (MainWindow.settings?.IntervalloGiorniControlloTesti)
        {
            case 0:
                AggiornamentiTestiMai.IsChecked = true;
                break;
            case 1:
                AggiornamentiTestiGiorno.IsChecked = true;
                break;
            case 7:
                AggiornamentiTestiSettimana.IsChecked = true;
                break;
            case 30:
                AggiornamentiTestiMese.IsChecked = true;
                break;
            default:
                AggiornamentiTestiSettimana.IsChecked = true;
                break;
        }

        nonSalvare = false;

        this.Unloaded += OptionsToolView_Unloaded;
    }

    private void OptionsToolView_Unloaded(object sender, RoutedEventArgs e)
    {
        GridLibri.CommitEdit(DataGridEditingUnit.Row, true);

        SalvaDataGridLibri();
    }

    internal void InitializeTextsPreferences()
    {
        InitializeBiblePreferences();
        InitializeDictionaries();
    }

    private void InitializeBiblePreferences()
    {
        // 1. Fetch available Bibles
        Collection<string> bibles = MainWindow.Testi.NomiVersioni(TestoTipi.Bibbia);

        // 2. Map them to a list and insert an empty placeholder at index 0
        var comboBoxItems = bibles.Select(b => new { Nome = b, Titolo = b }).ToList();
        comboBoxItems.Insert(0, new
        {
            Nome = "",
            Titolo = (string)(Application.Current.TryFindResource("OpzioniTestiBibbiaPreferitaNessuna") ?? "(none)")
        });

        // 3. Assign the sources independently
        ComboPref1.ItemsSource = comboBoxItems;
        ComboPref2.ItemsSource = comboBoxItems;
        ComboPref3.ItemsSource = comboBoxItems;

        ComboPref1.SelectedValue = MainWindow.settings.BibbiaPreferita1 ?? string.Empty;
        ComboPref2.SelectedValue = MainWindow.settings.BibbiaPreferita2 ?? string.Empty;
        ComboPref3.SelectedValue = MainWindow.settings.BibbiaPreferita3 ?? string.Empty;
    }

    private void InitializeDictionaries()
    {
        ComboDizionarioInglese.Items.Clear();
        ComboDizionarioItaliano.Items.Clear();
        ComboDizionarioGreco.Items.Clear();
        ComboDizionarioEbraico.Items.Clear();
        ComboDizionarioLatino.Items.Clear();

        Collection<string> dizionari = MainWindow.Testi.NomiVersioni(TestoTipi.Dizionario);
        foreach (string dizionario in dizionari)
        {
            switch (LinguaPrincipale(MainWindow.Testi.Info(dizionario).Lingua).ToLowerInvariant())
            {
                case "en":
                    ComboDizionarioInglese.Items.Add(dizionario);
                    break;
                case "it":
                    ComboDizionarioItaliano.Items.Add(dizionario);
                    break;
                case "el":
                    ComboDizionarioGreco.Items.Add(dizionario);
                    break;
                case "he":
                    ComboDizionarioEbraico.Items.Add(dizionario);
                    break;
                case "la":
                    ComboDizionarioLatino.Items.Add(dizionario);
                    break;
                default:
                    break;
            }
        }
        ComboDizionarioInglese.SelectedValue = MainWindow.settings?.DizionarioInglese ?? string.Empty;
        ComboDizionarioItaliano.SelectedValue = MainWindow.settings?.DizionarioItaliano ?? string.Empty;
        ComboDizionarioGreco.SelectedValue = MainWindow.settings?.DizionarioGreco ?? string.Empty;
        ComboDizionarioEbraico.SelectedValue = MainWindow.settings?.DizionarioEbraico ?? string.Empty;
        ComboDizionarioLatino.SelectedValue = MainWindow.settings?.DizionarioLatino ?? string.Empty;
    }

    /// <summary>Nome mostrato nella ComboBox voci e nome reale (quello salvato in
    /// AppSettings.VoceNome e usato da LettoreVoce per selezionare la voce) - separati perché
    /// l'utente ha chiesto di togliere "Microsoft" dal nome mostrato, ma il nome REALE deve
    /// restare quello esatto riportato da Windows, altrimenti la selezione salvata non
    /// corrisponderebbe più a nessuna voce installata.</summary>
    private sealed record VoceVisualizzata(string NomeVisualizzato, string NomeReale, string Lingua);

    private void InitializeVoiceSettings()
    {
        VoceCombo.Items.Clear();
        try
        {
            // Elenco letto da System.Speech.Synthesis (SAPI5), coerente con LettoreVoce.cs -
            // prima usava Windows.Media.SpeechSynthesis (WinRT), i cui nomi/Id non
            // corrisponderebbero piu' a quelli usati dal motore di lettura reale (vedi changelog
            // 2026-07-18: le voci OneCore installate non riportano marcatori per-parola tramite
            // l'API WinRT, ma li riportano tramite questo livello SAPI5 classico).
            using SpeechSynthesizer synthEnumerazione = new();
            List<VoceVisualizzata> voci = [.. synthEnumerazione.GetInstalledVoices()
                .Select(v => v.VoiceInfo)
                .Select(vi => new VoceVisualizzata(TogliMicrosoft(vi.Name) + FormattaLingua(vi), vi.Name, vi.Culture?.TwoLetterISOLanguageName ?? ""))
                ];
            VoceCombo.ItemsSource = voci;
            VoceCombo.DisplayMemberPath = "NomeVisualizzato";
            VoceCombo.SelectedValuePath = "NomeReale";
            if (!string.IsNullOrEmpty(MainWindow.settings.VoceSintesiVocale))
                VoceCombo.SelectedValue = MainWindow.settings.VoceSintesiVocale;
            else if (voci.Count > 0)
                VoceCombo.SelectedIndex = 0;
        }
        catch { }

        if (VoceCombo.Items.Count == 0)
        {
            VoceCombo.IsEnabled = false;
        }
        else
        { // cerchiamo una voce predefinita: quello da Settings, una della lingua dell'interfaccia, o prima trovata
            string linguaImpostata = MainWindow.settings.Lingua?.Length >= 2
                ? MainWindow.settings.Lingua[..2].ToLower()
                : "";
            string voceImpostata = MainWindow.settings.VoceSintesiVocale ?? "";
            VoceVisualizzata? vocePossibile = null;

            foreach (VoceVisualizzata voice in VoceCombo.Items)
            {
                string nomeOriginale = voice.NomeReale ?? "";
                string linguaVoce = voice.Lingua ?? "";

                if (nomeOriginale.Equals(voceImpostata, StringComparison.OrdinalIgnoreCase))
                {
                    VoceCombo.SelectedItem = voice;
                    break;
                }
                else if (vocePossibile == null && linguaVoce == linguaImpostata)
                {
                    vocePossibile = voice;
                }
            }
            if (VoceCombo.SelectedIndex < 0)
            {
                if (vocePossibile != null)
                    VoceCombo.SelectedItem = vocePossibile;
                else if (VoceCombo.Items.Count > 0)
                    VoceCombo.SelectedIndex = 0;
                if (VoceCombo.SelectedItem is VoceVisualizzata voceSelezionata)
                {
                    MainWindow.settings.VoceSintesiVocale = voceSelezionata.NomeReale;
                }
            }
        }

        VoceDelTesto.IsChecked = MainWindow.settings.VoceDelTesto;

        VoceVelocita.Value = MainWindow.settings.VelocitaVoce * 10;
        VoceVelocitaValore.Text = (int)VoceVelocita.Value + "/20";

        VoceVolume.Value = MainWindow.settings.VolumeVoce;
        VoceVolumeValore.Text = MainWindow.settings.VolumeVoce + "%";

        VoceEvidenzia.IsChecked = MainWindow.settings.VoceEvidenzia;

        List<HighlightColorItem> items = [
            new() { Name = (string)Application.Current.TryFindResource("ColorRed") ?? "Red", Color = Colors.Red },
            new() { Name = (string)Application.Current.TryFindResource("ColorOrange") ?? "Orange", Color = Colors.Orange },
            new() { Name = (string)Application.Current.TryFindResource("ColorGold") ?? "Gold", Color = Colors.Gold },
            new() { Name = (string)Application.Current.TryFindResource("ColorYellow") ?? "Yellow", Color = Colors.Yellow },
            new() { Name = (string)Application.Current.TryFindResource("ColorGreen") ?? "Green", Color = Colors.LightGreen },
            new() { Name = (string)Application.Current.TryFindResource("ColorCyan") ?? "Cyan", Color = Colors.Cyan },
            new() { Name = (string)Application.Current.TryFindResource("ColorLightBlue") ?? "Light Blue", Color = Colors.LightSkyBlue },
            new() { Name = (string)Application.Current.TryFindResource("ColorPurple") ?? "Purple", Color = Colors.Plum },
            new() { Name = (string)Application.Current.TryFindResource("ColorPink") ?? "Pink", Color = Colors.Pink }
        ];

        ColorPickerEvidenzia.ItemsSource = items;
        ColorPickerEvidenzia.SelectedValue = items.FirstOrDefault(i => i.Color == MainWindow.settings.VoceEvidenziaColore);
    }

    /// <summary>Richiesto dall'utente: "Microsoft Cosimo" -> "Cosimo" nell'elenco voci - solo
    /// visualizzazione, il nome reale (usato per salvare/riconoscere la voce) resta invariato.</summary>
    private static string TogliMicrosoft(string nome)
    {
        return nome.Replace("Microsoft ", "", StringComparison.OrdinalIgnoreCase).Trim();
    }

    /// <summary>Richiesto dall'utente: aggiunge tra parentesi il codice lingua della voce (es.
    /// "(it)", "(en)") quando riconoscibile dalla Culture riportata da Windows, per distinguere a
    /// colpo d'occhio voci con lo stesso nome/lingua diversa.</summary>
    private static string FormattaLingua(VoiceInfo voce)
    {
        try
        {
            string codice = voce.Culture?.TwoLetterISOLanguageName ?? "";
            return string.IsNullOrEmpty(codice) ? "" : $" ({codice})";
        }
        catch { return ""; }
    }

    /// <summary>
    /// Loads data from Testi arrays/dictionary into the DataGrid.
    /// </summary>
    public void CaricaDataGridLibri()
    {
        libriCollection.Clear();

        // Fetch recognized abbreviations array (73 items, 0 to 72)
        string[] abbreviazioni = MainWindow.Testi.LibriAbbreviazioniRiconosciute.AbbreviazioniPerLibro();

        for (byte i = 1; i <= 73; i++)
        {
            string rawAbbr = abbreviazioni[i - 1] ?? string.Empty;

            // Remove trailing comma safely
            string abbFormatted = rawAbbr.TrimEnd(',');

            libriCollection.Add(new LibroModel
            {
                Id = i,
                Nome = MainWindow.Testi.libriNomi[i] ?? string.Empty,
                AbbreviazioneUsata = MainWindow.Testi.libriAbbreviazioniUsate[i] ?? string.Empty,
                AbbreviazioniRiconosciute = abbFormatted
            });
        }

        GridLibri.ItemsSource = libriCollection;
    }

    private void ColorPickerEvidenzia_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (nonSalvare) return;

        MainWindow.settings.VoceEvidenziaColore = ColorPickerEvidenzia.SelectedValue is HighlightColorItem item ? item.Color : Colors.Red;
    }

    private static void ApplicaFontAdEsempio(TextBlock tbEsempio, string categoria)
    {
        PropertyInfo? propNome = MainWindow.settings.Formato.GetType().GetProperty(categoria + "Nome");
        PropertyInfo? propDim = MainWindow.settings.Formato.GetType().GetProperty(categoria + "Dimensione");
        PropertyInfo? propGrassetto = MainWindow.settings.Formato.GetType().GetProperty(categoria + "Grassetto");
        PropertyInfo? propCorsivo = MainWindow.settings.Formato.GetType().GetProperty(categoria + "Corsivo");
        PropertyInfo? propSottolineato = MainWindow.settings.Formato.GetType().GetProperty(categoria + "Sottolineato");
        PropertyInfo? propColore = MainWindow.settings.Formato.GetType().GetProperty(categoria + "Colore");
        if (propNome != null && propDim != null && propGrassetto != null && propCorsivo != null && propSottolineato != null && propColore != null)
        {
            string? nome = propNome.GetValue(MainWindow.settings.Formato) as string;
            float? dim = (float?)propDim.GetValue(MainWindow.settings.Formato);
            bool? grassetto = (bool?)propGrassetto.GetValue(MainWindow.settings.Formato);
            bool? corsivo = (bool?)propCorsivo.GetValue(MainWindow.settings.Formato);
            bool? sottolineato = (bool?)propSottolineato.GetValue(MainWindow.settings.Formato);
            System.Windows.Media.Color? colore = (System.Windows.Media.Color?)propColore.GetValue(MainWindow.settings.Formato);
            tbEsempio.Text = nome + " " + dim;
            tbEsempio.FontFamily = new FontFamily(nome);
            try
            {
                tbEsempio.FontSize = dim != null ? (double)dim * 4.0 / 3.0 : 16;
            }
            catch
            {
                tbEsempio.FontSize = 12;
            }
            tbEsempio.FontWeight = grassetto != null ? (bool)grassetto ? FontWeights.Bold : FontWeights.Normal : FontWeights.Normal;
            tbEsempio.FontStyle = corsivo != null ? (bool)corsivo ? FontStyles.Italic : FontStyles.Normal : FontStyles.Normal;
            tbEsempio.TextDecorations = sottolineato != null ? (bool)sottolineato ? TextDecorations.Underline : null : null;

            UpdateFontColorTextBlock(tbEsempio, colore, Services.ThemeManager.IsDark(MainWindow.settings.ThemeMode));
        }
    }

    internal void UpdateFontColor(bool isDarkTheme)
    {
        UpdateFontColorTextBlock(FontPredefinitoEsempio, MainWindow.settings.Formato.FontColore, isDarkTheme);
        UpdateFontColorTextBlock(FontGrecoEsempio, MainWindow.settings.Formato.FontGrecoColore, isDarkTheme);
        UpdateFontColorTextBlock(FontEbraicoEsempio, MainWindow.settings.Formato.FontEbraicoColore, isDarkTheme);
        UpdateFontColorTextBlock(FontRicercaEsempio, MainWindow.settings.Formato.FontRicercaColore, isDarkTheme);
        UpdateFontColorTextBlock(FontRiferimentoEsempio, MainWindow.settings.Formato.FontRiferimentoColore, isDarkTheme);
    }

    private static void UpdateFontColorTextBlock(TextBlock tbEsempio, Color? colore, bool isDarkTheme)
    {
        if (isDarkTheme)
        {
            Brush fg = (Brush)Application.Current.FindResource("AppForegroundBrush");
            tbEsempio.Foreground = RtfColorTransformer.GetDarkThemedBrush(colore != null ? new SolidColorBrush((System.Windows.Media.Color)colore) : Brushes.Black, fg);
        }
        else
            tbEsempio.Foreground = colore != null ? new SolidColorBrush((System.Windows.Media.Color)colore) : Brushes.Black;
    }

    private void HelpFlyout_OnHelpClicked(object sender, RoutedEventArgs e)
    {
        MainWindow.MostraGuida((string)(Application.Current.TryFindResource("OpzioniTitolo") ?? "Options"));
    }

    private void OptionsTree_SelectedItemChanged(object sender, RoutedPropertyChangedEventArgs<object> e)
    {
        if (e.NewValue is TreeViewItem selectedItem)
        {
            FrameworkElement? targetElement = null;

            // Map the TreeViewItem names to their structural counterparts on the right side
            switch (selectedItem.Name)
            {
                case "TreeAspetto":
                    targetElement = SectionAspettoHeader;
                    break;
                case "NodeTheme":
                    targetElement = SectionTheme;
                    break;
                case "NodeLanguage":
                    targetElement = SectionLanguage;
                    break;
                case "TreeAmbiente":
                    targetElement = SectionAmbienteHeader;
                    break;
                case "NodeEditor":
                    targetElement = SectionEditor;
                    break;
                case "NodeHypertext":
                    targetElement = SectionHypertext;
                    break;
                case "NodeVoce":
                    targetElement = SectionVoce;
                    break;
                case "TreeFormato":
                    targetElement = SectionFormatoHeader;
                    break;
                case "NodeText":
                    targetElement = SectionText;
                    break;
                case "NodeReferences":
                    targetElement = SectionReferences;
                    break;
                case "NodeBooks":
                    targetElement = SectionBooks;
                    break;
                case "NodeFonts":
                    targetElement = SectionFonts;
                    break;
                case "TreeTesti":
                    targetElement = SectionTestiHeader;
                    break;
                case "NodeBibbiaPreferita":
                    targetElement = SectionBibbiaPreferita;
                    break;
                case "NodeDizionari":
                    targetElement = SectionDizionari;
                    break;
                case "TreeAggiornamenti":
                    targetElement = SectionAggiornamentiHeader;
                    break;
                case "NodeMessages":
                    targetElement = SectionMessaggi;
                    break;
                case "NodeTextUpdates":
                    targetElement = SectionAggiornamentiTesti;
                    break;
            }

            if (targetElement != null)
            {
                // Calculate the exact target offset relative to the inner canvas container
                GeneralTransform transform = targetElement.TransformToVisual(RightContentStackPanel);
                Point relativeOffset = transform.Transform(new Point(0, 0));

                // Scroll the right viewport straight to the calculated Y position
                RightScrollViewer.ScrollToVerticalOffset(relativeOffset.Y);
            }
        }
    }

    private void SelectFont_Click(object sender, RoutedEventArgs e)
    {
        FormatoTesto f = MainWindow.Testi.Formato;
        FontDialog dlg;
        object conv;
        System.Windows.Media.Color chosenColor;
        switch (((Button)sender).Name)
        {
            case "Modifica":
                dlg = new FontDialog(allowSuperscript: false, f.FontNome, f.FontDimensione, f.FontGrassetto, f.FontCorsivo, f.FontSottolineato, false, f.FontColore.ToString())
                {
                    Owner = Window.GetWindow(this)
                };

                if (dlg.ShowDialog() == true)
                {
                    f.FontNome = MainWindow.settings.Formato.FontNome = dlg.SelectedFontFamily;
                    f.FontDimensione = MainWindow.settings.Formato.FontDimensione = dlg.SelectedFontSize;
                    f.FontGrassetto = MainWindow.settings.Formato.FontGrassetto = dlg.SelectedBold;
                    f.FontCorsivo = MainWindow.settings.Formato.FontCorsivo = dlg.SelectedItalic;
                    f.FontSottolineato = MainWindow.settings.Formato.FontSottolineato = dlg.SelectedUnderline;

                    // Safely convert brush string to Color to avoid CS8629
                    conv = ColorConverter.ConvertFromString(dlg.SelectedBrush);
                    chosenColor = conv is Color c1 ? c1 : f.FontColore; // fallback to current color if parse fails
                    f.FontColore = MainWindow.settings.Formato.FontColore = chosenColor;

                    ApplicaFontAdEsempio(FontPredefinitoEsempio, "Font");
                    AggiornaDocumentiVisualizzazione();
                }
                break;
            case "ModificaGreco":
                dlg = new FontDialog(allowSuperscript: false, f.FontGrecoNome, f.FontGrecoDimensione, f.FontGrecoGrassetto, f.FontGrecoCorsivo, f.FontGrecoSottolineato, false, f.FontGrecoColore.ToString())
                {
                    Owner = Window.GetWindow(this)
                };

                if (dlg.ShowDialog() == true)
                {
                    f.FontGrecoNome = MainWindow.settings.Formato.FontGrecoNome = dlg.SelectedFontFamily;
                    f.FontGrecoDimensione = MainWindow.settings.Formato.FontGrecoDimensione = dlg.SelectedFontSize;
                    f.FontGrecoGrassetto = MainWindow.settings.Formato.FontGrecoGrassetto = dlg.SelectedBold;
                    f.FontGrecoCorsivo = MainWindow.settings.Formato.FontGrecoCorsivo = dlg.SelectedItalic;
                    f.FontGrecoSottolineato = MainWindow.settings.Formato.FontGrecoSottolineato = dlg.SelectedUnderline;

                    // Safely convert brush string to Color to avoid CS8629
                    conv = ColorConverter.ConvertFromString(dlg.SelectedBrush);
                    chosenColor = conv is Color c2 ? c2 : f.FontGrecoColore; // fallback to current color if parse fails
                    f.FontGrecoColore = MainWindow.settings.Formato.FontGrecoColore = chosenColor;

                    ApplicaFontAdEsempio(FontGrecoEsempio, "FontGreco");
                    AggiornaDocumentiVisualizzazione();
                }
                break;
            case "ModificaEbraico":
                dlg = new FontDialog(allowSuperscript: false, f.FontEbraicoNome, f.FontEbraicoDimensione, f.FontEbraicoGrassetto, f.FontEbraicoCorsivo, f.FontEbraicoSottolineato, false, f.FontEbraicoColore.ToString())
                {
                    Owner = Window.GetWindow(this)
                };

                if (dlg.ShowDialog() == true)
                {
                    f.FontEbraicoNome = MainWindow.settings.Formato.FontEbraicoNome = dlg.SelectedFontFamily;
                    f.FontEbraicoDimensione = MainWindow.settings.Formato.FontEbraicoDimensione = dlg.SelectedFontSize;
                    f.FontEbraicoGrassetto = MainWindow.settings.Formato.FontEbraicoGrassetto = dlg.SelectedBold;
                    f.FontEbraicoCorsivo = MainWindow.settings.Formato.FontEbraicoCorsivo = dlg.SelectedItalic;
                    f.FontEbraicoSottolineato = MainWindow.settings.Formato.FontEbraicoSottolineato = dlg.SelectedUnderline;

                    // Safely convert brush string to Color to avoid CS8629
                    conv = ColorConverter.ConvertFromString(dlg.SelectedBrush);
                    chosenColor = conv is Color c3 ? c3 : f.FontEbraicoColore; // fallback to current color if parse fails
                    f.FontEbraicoColore = MainWindow.settings.Formato.FontEbraicoColore = chosenColor;

                    ApplicaFontAdEsempio(FontEbraicoEsempio, "FontEbraico");
                    AggiornaDocumentiVisualizzazione();
                }
                break;
            case "ModificaRicerca":
                dlg = new FontDialog(allowSuperscript: false, f.FontRicercaNome, f.FontRicercaDimensione, f.FontRicercaGrassetto, f.FontRicercaCorsivo, f.FontRicercaSottolineato, false, f.FontRicercaColore.ToString())
                {
                    Owner = Window.GetWindow(this)
                };

                if (dlg.ShowDialog() == true)
                {
                    f.FontRicercaNome = MainWindow.settings.Formato.FontRicercaNome = dlg.SelectedFontFamily;
                    f.FontRicercaDimensione = MainWindow.settings.Formato.FontRicercaDimensione = dlg.SelectedFontSize;
                    f.FontRicercaGrassetto = MainWindow.settings.Formato.FontRicercaGrassetto = dlg.SelectedBold;
                    f.FontRicercaCorsivo = MainWindow.settings.Formato.FontRicercaCorsivo = dlg.SelectedItalic;
                    f.FontRicercaSottolineato = MainWindow.settings.Formato.FontRicercaSottolineato = dlg.SelectedUnderline;

                    // Safely convert brush string to Color to avoid CS8629
                    conv = ColorConverter.ConvertFromString(dlg.SelectedBrush);
                    chosenColor = conv is Color c3 ? c3 : f.FontRicercaColore; // fallback to current color if parse fails
                    f.FontRicercaColore = MainWindow.settings.Formato.FontRicercaColore = chosenColor;

                    ApplicaFontAdEsempio(FontRicercaEsempio, "FontRicerca");
                    AggiornaDocumentiVisualizzazione();
                }
                break;
            case "ModificaRiferimenti":
                dlg = new FontDialog(allowSuperscript: true, f.FontRiferimentoNome, f.FontRiferimentoDimensione, f.FontRiferimentoGrassetto, f.FontRiferimentoCorsivo, f.FontRiferimentoSottolineato, f.RiferimentoApice, f.FontRiferimentoColore.ToString())
                {
                    Owner = Window.GetWindow(this)
                };

                if (dlg.ShowDialog() == true)
                {
                    f.FontRiferimentoNome = MainWindow.settings.Formato.FontRiferimentoNome = dlg.SelectedFontFamily;
                    f.FontRiferimentoDimensione = MainWindow.settings.Formato.FontRiferimentoDimensione = dlg.SelectedFontSize;
                    f.FontRiferimentoGrassetto = MainWindow.settings.Formato.FontRiferimentoGrassetto = dlg.SelectedBold;
                    f.FontRiferimentoCorsivo = MainWindow.settings.Formato.FontRiferimentoCorsivo = dlg.SelectedItalic;
                    f.FontRiferimentoSottolineato = MainWindow.settings.Formato.FontRiferimentoSottolineato = dlg.SelectedUnderline;
                    f.RiferimentoApice = MainWindow.settings.Formato.RiferimentoApice = dlg.SelectedSuperscript;

                    // Safely convert brush string to Color to avoid CS8629
                    conv = ColorConverter.ConvertFromString(dlg.SelectedBrush);
                    chosenColor = conv is Color c3 ? c3 : f.FontRiferimentoColore; // fallback to current color if parse fails
                    f.FontRiferimentoColore = MainWindow.settings.Formato.FontRiferimentoColore = chosenColor;

                    ApplicaFontAdEsempio(FontRiferimentoEsempio, "FontRiferimento");
                    AggiornaDocumentiVisualizzazione();
                }
                break;
            default:
                break;
        }
    }

    private void ComboPref_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (nonSalvare) return;

        MainWindow.settings.BibbiaPreferita1 = ComboPref1.SelectedValue as string ?? string.Empty;
        MainWindow.settings.BibbiaPreferita2 = ComboPref2.SelectedValue as string ?? string.Empty;
        MainWindow.settings.BibbiaPreferita3 = ComboPref3.SelectedValue as string ?? string.Empty;
    }

    private void ComboDizionario_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (nonSalvare) return;

        MainWindow.settings.DizionarioInglese = ComboDizionarioInglese.SelectedValue as string ?? string.Empty;
        MainWindow.settings.DizionarioItaliano = ComboDizionarioItaliano.SelectedValue as string ?? string.Empty;
        MainWindow.settings.DizionarioGreco = ComboDizionarioGreco.SelectedValue as string ?? string.Empty;
        MainWindow.settings.DizionarioEbraico = ComboDizionarioEbraico.SelectedValue as string ?? string.Empty;
        MainWindow.settings.DizionarioLatino = ComboDizionarioLatino.SelectedValue as string ?? string.Empty;
    }

    private void BtnPredefinitiItaliano_Click(object sender, RoutedEventArgs e)
    {
        CambiaLingua("it");
    }

    private void BtnPredefinitiInglese_Click(object sender, RoutedEventArgs e)
    {
        CambiaLingua("en");
    }

    private void CambiaLingua(string lingua)
    {
        string nomi, abbUsate, abbRicono;
        if (lingua == "it")
        {
            nomi = Texts.LibriNomiItaliano;
            abbUsate = Texts.LibriAbbreviazioniUsateItaliano;
            abbRicono = Texts.LibriAbbreviazioniRiconosciuteItaliano;
        }
        else if (lingua == "en")
        {
            nomi = Texts.LibriNomiInglese;
            abbUsate = Texts.LibriAbbreviazioniUsateInglese;
            abbRicono = Texts.LibriAbbreviazioniRiconosciuteInglese;
        }
        else
        {
            return;
        }

        MainWindow.Testi.libriNomi = nomi.Split('|');
        MainWindow.Testi.libriAbbreviazioniUsate = abbUsate.Split('|');
        string[] libriAbbRic = abbRicono.Split('|', StringSplitOptions.RemoveEmptyEntries);
        string[] abbreviazioniDiLibro;
        MainWindow.Testi.LibriAbbreviazioniRiconosciute.Clear();
        for (byte i = 1; i <= 73; ++i)
        {
            abbreviazioniDiLibro = libriAbbRic[i - 1].Split(',');
            foreach (string abbreviazioneDiLibro in abbreviazioniDiLibro)
                MainWindow.Testi.LibriAbbreviazioniRiconosciute[abbreviazioneDiLibro] = i;
        }

        CaricaDataGridLibri();
        SalvaLibriASettings(libriAbbRic);
    }

    private string _valueBeforeEdit = string.Empty;

    private void GridLibri_PreparingCellForEdit(object sender, DataGridPreparingCellForEditEventArgs e)
    {
        // Capture the original text before the user modifies it
        if (e.EditingElement is TextBox tb)
        {
            _valueBeforeEdit = tb.Text;
        }
    }

    private void GridLibri_CellEditEnding(object sender, DataGridCellEditEndingEventArgs e)
    {
        // Ignore edits cancelled by pressing ESC
        if (e.EditAction == DataGridEditAction.Commit)
        {
            // If the user left the cell empty or filled with spaces, restore the original value
            if (e.EditingElement is TextBox tb && string.IsNullOrWhiteSpace(tb.Text))
            {
                tb.Text = _valueBeforeEdit;
            }

            // Wait for WPF to write the new value into the LibroModel property
            Dispatcher.BeginInvoke(new Action(() =>
            {
                SalvaDataGridLibri();
            }), System.Windows.Threading.DispatcherPriority.Background);
        }
    }

    /// <summary>
    /// Saves edited data from the DataGrid back into Testi arrays/dictionary.
    /// </summary>
    public void SalvaDataGridLibri()
    {
        // Commit any active cell editing before saving
        GridLibri.CommitEdit(DataGridEditingUnit.Row, true);

        string[] libriAbbRiconosciute = new string[74];
        MainWindow.Testi.LibriAbbreviazioniRiconosciute.Clear();

        foreach (LibroModel riga in libriCollection)
        {
            byte i = riga.Id;

            MainWindow.Testi.SetLibroNome(i, riga.Nome ?? string.Empty);
            MainWindow.Testi.SetLibroAbbreviazioneUsata(i, riga.AbbreviazioneUsata ?? string.Empty);

            if (!string.IsNullOrWhiteSpace(riga.AbbreviazioniRiconosciute))
            {
                string[] abbList = riga.AbbreviazioniRiconosciute.Split(
                    ',',
                    StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries
                );

                libriAbbRiconosciute[i] = riga.AbbreviazioniRiconosciute;
                foreach (string abb in abbList)
                {
                    try
                    {
                        MainWindow.Testi.LibriAbbreviazioniRiconosciute[abb] = i;
                    }
                    catch (ArgumentException)
                    {
                        // Ignore duplicate abbreviations or null keys
                    }
                }
            }
        }

        SalvaLibriASettings(libriAbbRiconosciute);
    }

    private static void SalvaLibriASettings(string[] abbreviazioniRiconosciute)
    {
        StringBuilder libriNomi = new("");
        StringBuilder libriAbbreviazioniUsate = new("");

        for (int i = 1; i <= 73; ++i)
        {
            libriNomi.Append('|').Append(MainWindow.Testi.GetLibroNome(i));
            libriAbbreviazioniUsate.Append('|').Append(MainWindow.Testi.GetLibroAbbreviazioneUsata(i));
        }
        MainWindow.settings.LibriNomi = libriNomi.ToString(); // diventa "|Genesi|Esodo|...|Apocalisse"
        MainWindow.settings.LibriAbbreviazioniUsate = libriAbbreviazioniUsate.ToString();
        MainWindow.settings.LibriAbbreviazioniRiconosciute = String.Join("|", abbreviazioniRiconosciute);
    }

    private void SettingChanged(object sender, RoutedEventArgs e)
    {
        if (nonSalvare) return;

        AppSettings _settings = MainWindow.settings;
        bool cambiaTema = false;
        bool cambiaLingua = false;
        bool cambiaFormato = false;

        _settings.EditorChiudere = EditorChiudere.IsChecked == true;
        _settings.IpertestoTooltip = IpertestoTooltip.IsChecked == true;
        _settings.IpertestoDizionario = IpertestoDizionario.IsChecked == true;

        // Impostazioni voce
        if (VoceCombo.SelectedItem is VoceVisualizzata voceSelezionata)
        {
            _settings.VoceSintesiVocale = voceSelezionata.NomeReale;
        }
        _settings.VoceDelTesto = VoceDelTesto.IsChecked == true;
        _settings.VelocitaVoce = VoceVelocita.Value / 10.0;
        _settings.VolumeVoce = (int)VoceVolume.Value;
        VoceVelocitaValore.Text = (int)VoceVelocita.Value + "/20";
        VoceVolumeValore.Text = (int)VoceVolume.Value + "%";
        _settings.VoceEvidenzia = VoceEvidenzia.IsChecked == true;
        _settings.VoceEvidenziaColore = ColorPickerEvidenzia.SelectedValue is HighlightColorItem item ? item.Color : Colors.Red;

        TestoVisualizzato testoVisualizzatoPrecedente = _settings.Formato.TestoVisualizzato;
        TestoVisualizzato testoVisualizzatoAttuale = TestoVersetti.IsChecked == true ? TestoVisualizzato.Versetti :
                                                  TestoParagrafi.IsChecked == true ? TestoVisualizzato.Paragrafi :
                                                  TestoNessuno.IsChecked == true ? TestoVisualizzato.Nessuno :
                                                  testoVisualizzatoPrecedente; // fallback al precedente se nessuno è selezionato
        if (testoVisualizzatoAttuale != testoVisualizzatoPrecedente)
        {
            _settings.Formato.TestoVisualizzato = testoVisualizzatoAttuale;
            cambiaFormato = true;
        }

        bool titoliVisualizzatiAttuali = TestoTitoli.IsChecked == true;
        if (titoliVisualizzatiAttuali != _settings.Formato.TitoliVisualizzati)
        {
            _settings.Formato.TitoliVisualizzati = titoliVisualizzatiAttuali;
            cambiaFormato = true;
        }

        RiferimentoTipo riferimentoTipoPrecedente = _settings.Formato.RiferimentoTipo;
        RiferimentoTipo riferimentoTipoAttuale = RiferimentiTipoDuePunti.IsChecked == true ? RiferimentoTipo.DuePunti :
            RiferimentiTipoVirgola.IsChecked == true ? RiferimentoTipo.Virgola :
            RiferimentiTipoCitazione.IsChecked == true ? RiferimentoTipo.Citazione :
            riferimentoTipoPrecedente;
        if (riferimentoTipoPrecedente != riferimentoTipoAttuale)
        {
            _settings.Formato.RiferimentoTipo = riferimentoTipoAttuale;
            cambiaFormato = true;
        }

        RiferimentoFormato riferimentoFormatoPrecedente = _settings.Formato.RiferimentoFormato;
        RiferimentoFormato riferimentoFormatoAttuale = RiferimentiFormatoIntero.IsChecked == true ? RiferimentoFormato.Intero :
            RiferimentiFormatoAbbreviazione.IsChecked == true ? RiferimentoFormato.Abbreviazione :
            RiferimentiFormatoNessuno.IsChecked == true ? RiferimentoFormato.Nessuno :
            riferimentoFormatoPrecedente;
        if (riferimentoFormatoPrecedente != riferimentoFormatoAttuale)
        {
            _settings.Formato.RiferimentoFormato = riferimentoFormatoAttuale;
            cambiaFormato = true;
        }

        RiferimentoPosto riferimentoPostoPrecedente = _settings.Formato.RiferimentoPosto;
        RiferimentoPosto riferimentoPostoAttuale = RiferimentiPosizionePrimaStessa.IsChecked == true ? RiferimentoPosto.PrimaStessaRiga :
            RiferimentiPosizionePrimaDiversa.IsChecked == true ? RiferimentoPosto.PrimaRigaDiversa :
            RiferimentiPosizioneDopo.IsChecked == true ? RiferimentoPosto.Dopo :
            riferimentoPostoPrecedente;
        if (riferimentoPostoPrecedente != riferimentoPostoAttuale)
        {
            _settings.Formato.RiferimentoPosto = riferimentoPostoAttuale;
            cambiaFormato = true;
        }

        ThemeState newTheme = ThemeDark.IsChecked == true ? ThemeState.Dark :
                                  ThemeLight.IsChecked == true ? ThemeState.Light : ThemeState.System;
        if (newTheme != _settings.ThemeMode)
        {
            _settings.ThemeMode = newTheme;
            Services.ThemeManager.ApplyTheme(_settings.ThemeMode);
            cambiaTema = true;
        }

        if (LanguageCombo.SelectedItem is FrameworkElement fe && fe.Tag is string lang)
        {
            if (lang != _settings.Lingua)
            {
                _settings.Lingua = lang;
                Services.LocalizationManager.ApplyLanguage(_settings.Lingua);
                cambiaLingua = true;

                string messaggio = lang == "it" ? "Vuoi usare anche i nomi e abbreviazioni dei libri della Bibbia in italiano?" : "Do you want to also use the English names and abbreviations of the Bible books?";
                MessageBoxResult confirmResult =
                    MessageBoxLPN.Show(Window.GetWindow(this),
                    messaggio,
                    (string)(Application.Current.TryFindResource("OpzioniLibriCambioLinguaTitolo") ?? "Language Change"),
                    MessageBoxButton.YesNo);

                if (confirmResult == MessageBoxResult.Yes)
                {
                    CambiaLingua(lang);
                }
            }
        }

        int agg = AggiornamentiMessaggiGiorno.IsChecked == true ? 1 :
                  AggiornamentiMessaggiSettimana.IsChecked == true ? 7 :
                  AggiornamentiMessaggiMese.IsChecked == true ? 30 :
                  0;
        if (agg != _settings.IntervalloGiorniControlloMessaggi)
        {
            _settings.IntervalloGiorniControlloMessaggi = agg;
        }

        int aggTesti = AggiornamentiTestiGiorno.IsChecked == true ? 1 :
                       AggiornamentiTestiSettimana.IsChecked == true ? 7 :
                       AggiornamentiTestiMese.IsChecked == true ? 30 :
                       0;
        if (aggTesti != _settings.IntervalloGiorniControlloTesti)
        {
            _settings.IntervalloGiorniControlloTesti = aggTesti;
        }

        if (Application.Current.MainWindow is MainWindow mw)
        {
            if (mw.FindName("Dock") is AvalonDock.DockingManager dock)
            {
                if (cambiaTema)
                {
                    Services.ThemeManager.ApplyDockTheme(dock, _settings.ThemeMode);
                    App.ThemeManager.HookSystemThemeChanges(dock, _settings.ThemeMode);
                }
                if (cambiaLingua)
                {
                    Services.LocalizationManager.RefreshToolTitles(dock.Layout);
                }
            }
            if (cambiaLingua)
            {
                mw.UpdateShortcutBindings(_settings.Lingua);
            }
        }

        if (cambiaFormato | cambiaTema)
        {
            AggiornaDocumentiVisualizzazione();
        }

        if (cambiaTema)
            HoverPopup.CambiaTema();
    }

    private static void AggiornaDocumentiVisualizzazione()
    {
        List<LayoutDocument>? viewers = ListViewerDocuments();

        if (viewers != null)
        {
            foreach (LayoutDocument d in viewers)
                (d.Content as ViewerDocumentView)?.CambiaFormato();
        }
    }
}
