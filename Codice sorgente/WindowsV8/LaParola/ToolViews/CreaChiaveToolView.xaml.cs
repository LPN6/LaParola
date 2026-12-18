using LaParola.Services;
using LaParola.Utilities;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Globalization;
using System.Runtime.CompilerServices;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Media;

namespace LaParola.ToolViews
{
    struct ParolaApparenze
    {
        /// <summary>
        /// La parola.
        /// </summary>
        public string Parola;
        /// <summary>
        /// Le apparenze della parola.
        /// </summary>
        public Riferimento Apparenze;
    }

    public enum TipoChiave
    {
        Parole,
        Radici
    }

    public enum OrdineChiave
    {
        Alfabetico,
        Numerico,
        Prima
    }

    /// <summary>
    /// Interaction logic for CreaChiaveToolView.xaml
    /// </summary>
    public partial class CreaChiaveToolView : UserControl, INotifyPropertyChanged
    {
        private string? _selectedVersione;
        private int _numeroMinimo = MainWindow.settings.CreaChiaveNumeroMinimo;
        private bool _conRiferimenti = MainWindow.settings.CreaChiaveConRiferimenti;
        private TipoChiave _tipo = MainWindow.settings.CreaChiaveTipo;
        private OrdineChiave _ordine = MainWindow.settings.CreaChiaveOrdine;
        private bool _escludiParoleAbilitato = MainWindow.settings.CreaChiaveEscludiParole;
        private string _paroleDaEscludereText = MainWindow.settings.CreaChiaveParoleDaEscludere;
        // Available items for the ComboBox
        public ObservableCollection<string> VersioneItems { get; } = [];

        public CreaChiaveToolView()
        {
            DataContext = this;

            InitializeComponent();

            // Initial load on startup
            AggiornaVersioniDisponibili();

            MostraPulsanteStato();
        }

        // Currently selected single item
        public string? SelectedVersione
        {
            get => _selectedVersione;
            set
            {
                if (_selectedVersione == value) return;
                _selectedVersione = value;
                OnPropertyChanged();

                SaveSelectedVersion();
            }
        }

        public TipoChiave Tipo
        {
            get => _tipo;
            set
            {
                if (_tipo == value) return;
                _tipo = value;

                // Notify UI of main state change
                OnPropertyChanged();

                // Notify both radio buttons to refresh their checked states
                OnPropertyChanged(nameof(IsTipoParole));
                OnPropertyChanged(nameof(IsTipoRadici));

                // Save selection to settings if needed
                MainWindow.settings.CreaChiaveTipo = _tipo;
            }
        }

        // Boolean wrapper for "Words" option
        public bool IsTipoParole
        {
            get => Tipo == TipoChiave.Parole;
            set { if (value) Tipo = TipoChiave.Parole; }
        }

        // Boolean wrapper for "Roots" option
        public bool IsTipoRadici
        {
            get => Tipo == TipoChiave.Radici;
            set { if (value) Tipo = TipoChiave.Radici; }
        }

        public OrdineChiave Ordine
        {
            get => _ordine;
            set
            {
                if (_ordine == value) return;
                _ordine = value;

                // Notify UI of main state change
                OnPropertyChanged();

                // Notify both radio buttons to refresh their checked states
                OnPropertyChanged(nameof(IsOrdineAlfabetico));
                OnPropertyChanged(nameof(IsOrdineNumerico));
                OnPropertyChanged(nameof(IsOrdinePrima));

                // Save selection to settings if needed
                MainWindow.settings.CreaChiaveOrdine = _ordine;
            }
        }

        public bool IsOrdineAlfabetico
        {
            get => Ordine == OrdineChiave.Alfabetico;
            set { if (value) Ordine = OrdineChiave.Alfabetico; }
        }

        public bool IsOrdineNumerico
        {
            get => Ordine == OrdineChiave.Numerico;
            set { if (value) Ordine = OrdineChiave.Numerico; }
        }

        public bool IsOrdinePrima
        {
            get => Ordine == OrdineChiave.Prima;
            set { if (value) Ordine = OrdineChiave.Prima; }
        }


        public int NumeroMinimo
        {
            get => _numeroMinimo;
            set
            {
                // Clamp value between 1 and 100
                int clamped = Math.Clamp(value, 1, 100);
                if (_numeroMinimo == clamped) return;

                _numeroMinimo = clamped;
                OnPropertyChanged();
                MainWindow.settings.CreaChiaveNumeroMinimo = _numeroMinimo;
            }
        }

        public bool ConRiferimenti
        {
            get => _conRiferimenti;
            set
            {
                if (_conRiferimenti == value) return;
                _conRiferimenti = value;
                OnPropertyChanged();
                MainWindow.settings.CreaChiaveConRiferimenti = _conRiferimenti;
            }
        }

        public bool EscludiParoleAbilitato
        {
            get => _escludiParoleAbilitato;
            set
            {
                if (_escludiParoleAbilitato == value) return;
                _escludiParoleAbilitato = value;
                OnPropertyChanged();
                MainWindow.settings.CreaChiaveEscludiParole = _escludiParoleAbilitato;
            }
        }

        public string ParoleDaEscludereText
        {
            get => _paroleDaEscludereText;
            set
            {
                if (_paroleDaEscludereText == value) return;
                _paroleDaEscludereText = value;
                OnPropertyChanged();
                MainWindow.settings.CreaChiaveParoleDaEscludere = _paroleDaEscludereText;
            }
        }

        // Helper method to get clean list of individual words in C#
        public List<string> GetParoleDaEscludereList()
        {
            if (!EscludiParoleAbilitato || string.IsNullOrWhiteSpace(ParoleDaEscludereText))
                return [];

            return [.. ParoleDaEscludereText
                .Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries)
                .Select(w => w.Trim())
                .Where(w => !string.IsNullOrEmpty(w))
                .Distinct()];
        }

        #region INotifyPropertyChanged
        public event PropertyChangedEventHandler? PropertyChanged;
        private void OnPropertyChanged([CallerMemberName] string? name = null)
            => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
        #endregion

        // Public method accessible by the removal coordinator
        public void AggiornaVersioniDisponibili()
        {
            List<string> available = [.. MainWindow.Testi.NomiVersioni()];
            HashSet<string> availableSet = [.. available];
            List<string> savedSelected = [];
            if (!string.IsNullOrEmpty(MainWindow.settings.CreaChiaveVersioneSelezionata))
            {
                savedSelected.Add(MainWindow.settings.CreaChiaveVersioneSelezionata);
            }

            // Build UI items cleanly
            VersioneItems.Clear();
            foreach (string v in available)
            {
                VersioneItems.Add(v);
            }

            // Pick the first saved selection that still exists, or default to the first available item
            SelectedVersione = savedSelected.FirstOrDefault(v => availableSet.Contains(v))
                               ?? available.FirstOrDefault();

            SaveSelectedVersion();
        }

        private void SaveSelectedVersion()
        {
            MostraPulsanteStato();
            MainWindow.settings.CreaChiaveVersioneSelezionata = SelectedVersione ?? "";
            if (!string.IsNullOrEmpty(SelectedVersione))
            {
                TestoTipi tipo = MainWindow.Testi.Info(SelectedVersione).Tipo;
                bool bibbiaComm = ((tipo & TestoTipi.Bibbia) == TestoTipi.Bibbia || (tipo & TestoTipi.Commentario) == TestoTipi.Commentario);
                labBrano.Visibility = bibbiaComm ? Visibility.Visible : Visibility.Collapsed;
                tbBrano.Visibility = bibbiaComm ? Visibility.Visible : Visibility.Collapsed;
            }
        }

        private void HelpFlyout_OnHelpClicked(object sender, RoutedEventArgs e)
        {
            MainWindow.MostraGuida((string)(Application.Current.TryFindResource("CreaChiaveTitolo") ?? "Create Concordance"));
        }

        private void MostraPulsanteStato()
        {
            if (!string.IsNullOrWhiteSpace(_selectedVersione))
            {
                PulCreaChiave.IsEnabled = true;

                GbTipo.Visibility = MainWindow.Testi.EsistonoRadici(_selectedVersione) ? Visibility.Visible : Visibility.Collapsed;
                CbEscludiParole.Visibility = GbTipo.Visibility;
                TbEscludiParole.Visibility = GbTipo.Visibility;
            }
            else
            {
                PulCreaChiave.IsEnabled = false;
            }
        }

        private async void CreaChiave_Click(object sender, RoutedEventArgs e)
        {
            string brano = tbBrano.Text;
            if (string.IsNullOrWhiteSpace(_selectedVersione))
                return;
            string versione = _selectedVersione;

            if (GbTipo.Visibility == Visibility.Collapsed)
            {
                IsTipoParole = true;
                _escludiParoleAbilitato = true;
            }

            int ordine = 0;
            if (IsOrdineNumerico)
                ordine = 1;
            else if (IsOrdinePrima)
                ordine = 2;

            await ChiaveInEditorAsync(brano, versione, IsTipoParole, _escludiParoleAbilitato, _paroleDaEscludereText, ordine, _numeroMinimo, _conRiferimenti);
        }

        public static async Task ChiaveInEditorAsync(
                    string brano,
                    string versione,
                    bool diParole,
                    bool nonRadiciComuni,
                    string radiciComuni,
                    int ordine,
                    int numeroMinimo,
                    bool conRiferimenti)
        {
            int itemsCount = diParole ? MainWindow.Testi.Parole(versione).Length : MainWindow.Testi.Radici(versione).Length;
            int limiteProgresso = (ordine != 0) ? itemsCount * 2 : itemsCount;

            // Parse common roots/words to exclude into a HashSet for fast lookup
            HashSet<string> radiciComuniSet = [];
            if (nonRadiciComuni && !string.IsNullOrWhiteSpace(radiciComuni))
            {
                radiciComuniSet = new HashSet<string>(
                    radiciComuni.Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries).Select(s => s.Trim()),
                    StringComparer.OrdinalIgnoreCase
                );
            }

            string statusMsg = (string)(Application.Current.TryFindResource("CreaChiaveCreazione") ?? "Creating the concordance...");

            // 1. Start Status Task (auto-removed from UI via using/Dispose when method completes)
            using StatusTask status = StatusService.AvviaTask(statusMsg, isIndeterminate: false);

            // 2. Run computation off the UI thread
            string testoRtf = await Task.Run(() => CreaTestoDiChiave(
                brano,
                versione,
                diParole,
                nonRadiciComuni,
                radiciComuniSet,
                ordine,
                numeroMinimo,
                conRiferimenti,
                statusMsg,
                status
            ));

            // 3. Back on the UI thread: Render and load document in active editor
            string titoloFinestra = (string)(Application.Current.TryFindResource("CreaChiaveChiaveTitolo") ?? "Concordance of") + " ";
            if (string.IsNullOrEmpty(brano))
                titoloFinestra += MainWindow.Testi.Info(versione).Abbreviazione;
            else
                titoloFinestra += brano + " (" + MainWindow.Testi.Info(versione).Abbreviazione + ") ";

            FlowDocument doc = Texts.LoadRtfToFlowDocumentOnUiThread(testoRtf);
            Brush fg = (Brush)Application.Current.FindResource("AppForegroundBrush");
            RtfColorTransformer.ApplyThemeToDocument(doc, true, fg, true);

            App.DockingHost.SendFlowDocumentToActiveEditor(doc, titoloFinestra, versione);

            status.Update((string)(Application.Current.TryFindResource("CreaChiaveCreata") ?? "Concordance created"), 100.0);
            await Task.Delay(5000); // lasciare il messaggio, poi scompare dopo 5 secondi
        }

        private static string CreaTestoDiChiave(
            string brano,
            string versione,
            bool diParole,
            bool nonRadiciComuni,
            HashSet<string> radiciComuniSet,
            int ordine,
            int numeroMinimo,
            bool conRiferimenti,
            string statusMsg,
            StatusTask status)
        {
            Riferimento branoDaMostrare = MainWindow.Testi.ConvertiRiferimento(brano);
            StringBuilder testo = new(32768);
            testo.Append(MainWindow.Testi.RtfIntestazione());
            int limiteProgresso, passoStato;
            int nPassi = 25;

            if (diParole)
            {
                string[] parole = MainWindow.Testi.Parole(versione);
                int nParole = parole.Length;

                HashSet<string>? excludedWords = null;
                if (nonRadiciComuni)
                {
                    excludedWords = new HashSet<string>(StringComparer.Ordinal);
                    foreach (string radiceComune in radiciComuniSet)
                    {
                        Collection<string> paroleDiRadice = MainWindow.Testi.ParoleDiRadice(radiceComune, versione);
                        foreach (string parola in paroleDiRadice)
                        {
                            excludedWords.Add(parola);
                        }
                    }
                }

                // Filter valid words upfront so we never search excluded or empty entries
                List<string> paroleValide = new(nParole);
                for (int i = 0; i < nParole; i++)
                {
                    string p = parole[i];
                    if (!string.IsNullOrEmpty(p) && (excludedWords == null || !excludedWords.Contains(p)))
                    {
                        paroleValide.Add(p);
                    }
                }
                int nParoleValide = paroleValide.Count;
                limiteProgresso = (ordine != 0) ? nParoleValide * 2 : nParoleValide;
                passoStato = Math.Max(1, limiteProgresso / nPassi); // Update progress every 100/nPassi % or at least every 1 item

                if (ordine == 1)
                {
                    ParolaApparenze[] paroleEApparenze = new ParolaApparenze[nParoleValide];
                    for (int i = 0; i < nParoleValide; ++i)
                    {
                        paroleEApparenze[i].Parola = paroleValide[i];
                        paroleEApparenze[i].Apparenze = MainWindow.Testi.RicercaParolaInBrano(paroleValide[i], branoDaMostrare, versione);
                        if (i % passoStato == 0)
                            status.Update(statusMsg, (double)i / limiteProgresso * 100.0);
                    }

                    Array.Sort(paroleEApparenze, (a, b) => b.Apparenze.Count.CompareTo(a.Apparenze.Count));

                    for (int i = 0; i < nParoleValide; ++i)
                    {
                        testo.Append(RigaDiChiave(paroleEApparenze[i].Parola, paroleEApparenze[i].Apparenze, numeroMinimo, conRiferimenti));
                        if (i % passoStato == 0) // Update progress every passoStato items to reduce UI overhead
                            status.Update(statusMsg, (double)(nParoleValide + i) / limiteProgresso * 100.0);
                    }
                }
                else if (ordine == 2)
                {
                    ParolaApparenze[] items = new ParolaApparenze[nParoleValide];
                    for (int i = 0; i < nParoleValide; ++i)
                    {
                        items[i].Parola = paroleValide[i];
                        items[i].Apparenze = MainWindow.Testi.RicercaParolaInBrano(paroleValide[i], branoDaMostrare, versione);
                        if (i % passoStato == 0)
                            status.Update(statusMsg, (double)i / limiteProgresso * 100.0);
                    }
                    Array.Sort(items, 0, nParoleValide, Comparer<ParolaApparenze>.Create((x, y) => new Riferimento().Compare(x.Apparenze, y.Apparenze)));

                    for (int i = 0; i < nParoleValide; ++i)
                    {
                        testo.Append(RigaDiChiave(items[i].Parola, items[i].Apparenze, numeroMinimo, conRiferimenti));
                        if (i % passoStato == 0)
                            status.Update(statusMsg, (double)(nParoleValide + i) / limiteProgresso * 100.0);
                    }
                }
                else // Alfabetico
                {
                    for (int i = 0; i < nParoleValide; ++i)
                    {
                        Riferimento apparenze = MainWindow.Testi.RicercaParolaInBrano(paroleValide[i], branoDaMostrare, versione);
                        testo.Append(RigaDiChiave(paroleValide[i], apparenze, numeroMinimo, conRiferimenti));
                        if (i % passoStato == 0)
                            status.Update(statusMsg, (double)i / limiteProgresso * 100.0);
                    }
                }
                testo.Append('}');
            }
            else // Radici
            {
                string[] radici = MainWindow.Testi.Radici(versione);
                int nRadici = radici.Length;

                HashSet<string>? radiciEscluse = nonRadiciComuni ? new HashSet<string>(radiciComuniSet, StringComparer.Ordinal) : null;

                List<string> radiciValide = new(nRadici);
                int primaRadiceDaRicercare = (radici.Length > 0 && radici[0] == "*" ? 1 : 0);

                if (primaRadiceDaRicercare == 1)
                {
                    radiciValide.Add("*");
                }

                for (int i = primaRadiceDaRicercare; i < nRadici; ++i)
                {
                    string r = radici[i];
                    if (!string.IsNullOrEmpty(r) && (radiciEscluse == null || !radiciEscluse.Contains(r)))
                    {
                        radiciValide.Add(r);
                    }
                }
                int nRadiciValide = radiciValide.Count;
                limiteProgresso = (ordine != 0) ? nRadiciValide * 2 : nRadiciValide;
                passoStato = Math.Max(1, limiteProgresso / nPassi); // Update progress every 100/nPassi % or at least every 1 item

                if (ordine == 1)
                {
                    ParolaApparenze[] items = new ParolaApparenze[nRadiciValide];
                    for (int i = 0; i < nRadiciValide; ++i)
                    {
                        items[i].Parola = radiciValide[i];
                        items[i].Apparenze = (radiciValide[i] == "*")
                            ? new Riferimento()
                            : MainWindow.Testi.RicercaRadiceInBrano(radiciValide[i], branoDaMostrare, versione);
                        if (i % passoStato == 0)
                            status?.Update(statusMsg, (double)i / limiteProgresso * 100.0);
                    }

                    Array.Sort(items, (a, b) => b.Apparenze.Count.CompareTo(a.Apparenze.Count));

                    for (int i = 0; i < nRadiciValide; ++i)
                    {
                        testo.Append(RigaDiChiave(items[i].Parola, items[i].Apparenze, numeroMinimo, conRiferimenti));
                        if (i % passoStato == 0)
                            status?.Update(statusMsg, (double)(nRadiciValide + i) / limiteProgresso * 100.0);
                    }
                }
                else if (ordine == 2)
                {
                    ParolaApparenze[] items = new ParolaApparenze[nRadiciValide];
                    for (int i = 0; i < nRadiciValide; ++i)
                    {
                        items[i].Parola = radiciValide[i];
                        items[i].Apparenze = (radiciValide[i] == "*")
                            ? new Riferimento()
                            : MainWindow.Testi.RicercaRadiceInBrano(radiciValide[i], branoDaMostrare, versione);
                        if (i % passoStato == 0)
                            status?.Update(statusMsg, (double)i / limiteProgresso * 100.0);
                    }

                    Array.Sort(items, 0, nRadiciValide, Comparer<ParolaApparenze>.Create((x, y) => new Riferimento().Compare(x.Apparenze, y.Apparenze)));

                    for (int i = 0; i < nRadiciValide; ++i)
                    {
                        testo.Append(RigaDiChiave(items[i].Parola, items[i].Apparenze, numeroMinimo, conRiferimenti));
                        if (i % passoStato == 0)
                            status?.Update(statusMsg, (double)(nRadiciValide + i) / limiteProgresso * 100.0);
                    }
                }
                else // Alfabetico
                {
                    for (int i = 0; i < nRadiciValide; ++i)
                    {
                        Riferimento apparenze = (radiciValide[i] == "*")
                            ? new Riferimento()
                            : MainWindow.Testi.RicercaRadiceInBrano(radiciValide[i], branoDaMostrare, versione);
                        testo.Append(RigaDiChiave(radiciValide[i], apparenze, numeroMinimo, conRiferimenti));
                        if (i % passoStato == 0) // Update progress every passoStato items to reduce UI overhead
                            status?.Update(statusMsg, (double)i / limiteProgresso * 100.0);
                    }
                }
                testo.Append('}');
            }

            return testo.ToString();
        }

        private static string RigaDiChiave(string parola, Riferimento apparenze, int numeroMinimo, bool conRiferimenti)
        {
            if (apparenze.Count < numeroMinimo)
                return "";

            StringBuilder riga = new(parola);
            if (conRiferimenti)
            {
                riga.Append(" (").Append(apparenze.Count.ToString(CultureInfo.CurrentCulture)).Append("): ");
                if (apparenze.Versetti)
                {
                    string[] separatori = MainWindow.Testi.SeparatoriNeiRiferimenti();
                    foreach (byte[] brano in apparenze.Brani)
                        riga.Append(MainWindow.Testi.GetLibroAbbreviazioneUsata(brano[0])).Append(separatori[0]).Append(brano[1].ToString(CultureInfo.InvariantCulture)).Append(separatori[1]).Append(brano[2].ToString(CultureInfo.InvariantCulture)).Append(", ");
                }
                else
                {
                    foreach (string nota in apparenze.Note)
                    {
                        if (nota[0] == '#') // Nota su un brano
                            riga.Append(MainWindow.Testi.ConvertiTitoloNotaARiferimento(nota)).Append(", ");
                        else // Nota con un titolo
                            riga.Append(nota).Append(", ");
                    }
                }
            }
            else
            {
                riga.Append(": ").Append(apparenze.Count.ToString(CultureInfo.CurrentCulture));
            }

            if (conRiferimenti && riga.Length >= 2 && riga[^1] == ' ' && riga[^2] == ',')
            {
                riga.Length -= 2;
            }

            riga.Append(@"\par ");
            return riga.ToString();
        }
    }
}
