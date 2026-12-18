using LaParola.Services;
using LaParola.Utilities;
using System.Collections.ObjectModel;
using System.Globalization;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Threading;

namespace LaParola.ToolViews
{
    /// <summary>
    /// Interaction logic for InformazioniToolView.xaml
    /// </summary>
    public partial class InformazioniToolView : UserControl
    {
        private bool creatingTreeView = false;

        public InformazioniToolView()
        {
            InitializeComponent();
        }

        private void HelpFlyout_OnHelpClicked(object sender, RoutedEventArgs e)
        {
            MainWindow.MostraGuida((string)(Application.Current.TryFindResource("RaccogliInformazioniTitolo") ?? "Collect Information"));
        }

        // Trigger search when pressing Enter inside the TextBox
        private void TxtSearchQuery_KeyDown(object sender, KeyEventArgs e)
        {
            if (e.Key == Key.Enter)
            {
                ExecuteSearch();
                e.Handled = true;
            }
        }

        private void TxtSearchQuery_KeyUp(object sender, System.Windows.Input.KeyEventArgs e)
        {
            BtnExecuteSearch.IsEnabled = !string.IsNullOrWhiteSpace(TxtSearchQuery.Text);
        }

        // Trigger search when clicking the Search Button
        private void BtnExecuteSearch_Click(object sender, RoutedEventArgs e)
        {
            ExecuteSearch();
        }

        #region data records for ExecuteSearch
        private sealed record VoceAlberoDati(
            string Header,
            object? Tag,
            IReadOnlyList<VoceAlberoDati> Figli);

        private sealed record RisultatiRiferimentoDati(
            List<string> VersioniBibbia,
            List<string> VersioniCommentario,
            List<VoceAlberoDati> CollezioniCitazioni,
            List<VoceAlberoDati> BraniParalleli);

        private sealed record RisultatiParolaDati(
            List<VoceAlberoDati> Bibbie,
            List<VoceAlberoDati> NoteDizionario,
            List<VoceAlberoDati> CollezioniNote,
            List<string> Immagini,
            List<VoceAlberoDati> Segnalibri);

        private sealed record VoceMenuSnapshot(
    string Header,
    string Riferimento,
    IReadOnlyList<VoceMenuSnapshot> SottoVoci);

        private static VoceMenuSnapshot CreaSnapshotMenu(MenuItem voce)
        {
            string header = voce.Header as string ?? voce.Header?.ToString() ?? string.Empty;
            string riferimento = voce.Tag as string ?? string.Empty;

            List<VoceMenuSnapshot> figli = [.. voce.Items
                .OfType<MenuItem>()
                .Select(CreaSnapshotMenu)];

            return new VoceMenuSnapshot(header, riferimento, figli);
        }

        private static VoceAlberoDati? ControllaSegnalibriDati(
            VoceMenuSnapshot menuVoce,
            string testoDaRicercare,
            bool aggiungiNodo)
        {
            string headerTesto = menuVoce.Header;
            bool corrisponde = headerTesto.Contains(testoDaRicercare, StringComparison.OrdinalIgnoreCase);
            bool aggiungiSottoNodi = aggiungiNodo || corrisponde;

            VoceAlberoDati? nodoCorrente = null;
            string? tagVisualizza = null;

            if (!string.IsNullOrEmpty(menuVoce.Riferimento))
            {
                try
                {
                    string normalizzato = MainWindow.Testi.NormalizzaRiferimentoSegnalibro(menuVoce.Riferimento);
                    tagVisualizza = $"visualizza \"{normalizzato}\"";
                }
                catch
                {
                    // Non-passage tag or invalid reference; leave Tag null
                }
            }

            List<VoceAlberoDati> figliAggiunti = [];
            foreach (VoceMenuSnapshot sottoVoce in menuVoce.SottoVoci)
            {
                VoceAlberoDati? figlio = ControllaSegnalibriDati(sottoVoce, testoDaRicercare, aggiungiSottoNodi);
                if (figlio is not null)
                {
                    figliAggiunti.Add(figlio);
                }
            }

            if (aggiungiSottoNodi || figliAggiunti.Count > 0)
            {
                nodoCorrente = new VoceAlberoDati(
                    Header: headerTesto,
                    Tag: tagVisualizza,
                    Figli: figliAggiunti);
            }

            return nodoCorrente;
        }
        #endregion

        private async void ExecuteSearch()
        {
            if (creatingTreeView)
                return;

            string query = (TxtSearchQuery.Text ?? string.Empty).Trim();
            if (string.IsNullOrEmpty(query))
                return;

            creatingTreeView = true;

            bool infoSuRiferimento;
            if (query.StartsWith('<') && query.EndsWith('>'))
            {
                query = query[1..^1];
                infoSuRiferimento = false;
            }
            else
            {
                infoSuRiferimento = char.IsDigit(query[^1]);
            }

            ResultsTreeView.Items.Clear();

            string statusMessaggio = Application.Current.TryFindResource("RaccogliInformazioniInCorso") as string
                ?? "Looking for information";
            using StatusTask status = StatusService.AvviaTask(statusMessaggio, isIndeterminate: false);
            status.Update(statusMessaggio, percent: 0);

            int sezioniCompletate = 0;

            try
            {
                if (infoSuRiferimento) // riferimento (7 sections)
                {
                    const int totaleSezioniRiferimento = 7;

                    Riferimento riferimentoParsed = MainWindow.Testi.ConvertiRiferimento(query);
                    if (riferimentoParsed.Count == 0)
                    {
                        MessageBoxLPN.Show(
                            Application.Current.MainWindow,
                            Application.Current.TryFindResource("RaccogliInformazioniRiferimentoNonValido") as string
                                ?? "Bible reference not recognised.",
                            Application.Current.TryFindResource("Errore") as string
                                ?? "Error");
                        return;
                    }

                    // Section 1: Bible versions
                    List<string> versioniConBrano = await Task.Run(() =>
                    {
                        List<string> versioniTrovate = [];
                        if (riferimentoParsed.Brani.Count > 0)
                        {
                            foreach (string versione in MainWindow.Testi.NomiVersioni(TestoTipi.Bibbia))
                            {
                                if (MainWindow.Testi.EsisteBrano(riferimentoParsed, versione))
                                    versioniTrovate.Add(versione);
                            }
                        }
                        return versioniTrovate;
                    });
                    AvanzaStatusBar(status, statusMessaggio, ref sezioniCompletate, totaleSezioniRiferimento);
                    await CediPerRenderingAsync();

                    // Section 2: Commentaries
                    List<string> commentariConBrano = await Task.Run(() =>
                    {
                        List<string> versioniTrovate = [];
                        if (riferimentoParsed.Brani.Count > 0)
                        {
                            foreach (string versione in MainWindow.Testi.NomiVersioni(TestoTipi.Commentario))
                            {
                                if (MainWindow.Testi.EsisteBrano(riferimentoParsed, versione))
                                    versioniTrovate.Add(versione);
                            }
                        }
                        return versioniTrovate;
                    });
                    AvanzaStatusBar(status, statusMessaggio, ref sezioniCompletate, totaleSezioniRiferimento);
                    await CediPerRenderingAsync();

                    // Sections 3, 4, 5: Bible / Concordance / Similar Verses / Definitions + Commentary nodes
                    if (versioniConBrano.Count > 0)
                    {
                        TreeViewItem bibbiaNode = new()
                        {
                            Header = Application.Current.TryFindResource("RaccogliInformazioniBibbia") as string ?? "Bible",
                            IsExpanded = false
                        };
                        ResultsTreeView.Items.Add(bibbiaNode);

                        TreeViewItem chiaveNode = new()
                        {
                            Header = Application.Current.TryFindResource("RaccogliInformazioniChiave") as string ?? "Concordance",
                            IsExpanded = false
                        };
                        ResultsTreeView.Items.Add(chiaveNode);

                        TreeViewItem similiNode = new()
                        {
                            Header = Application.Current.TryFindResource("RaccogliInformazioniSimili") as string ?? "Similar Verses",
                            IsExpanded = false
                        };
                        ResultsTreeView.Items.Add(similiNode);

                        TreeViewItem definizioniNode = new()
                        {
                            Header = Application.Current.TryFindResource("RaccogliInformazioniDefinizioni") as string ?? "Definitions",
                            IsExpanded = false
                        };
                        ResultsTreeView.Items.Add(definizioniNode);

                        foreach (string versione in versioniConBrano)
                        {
                            bibbiaNode.Items.Add(new TreeViewItem
                            {
                                Header = versione,
                                Tag = new AzioneInfo
                                {
                                    Azione = AzioneTipo.Mostra,
                                    RiferimentoStringa = query,
                                    Brano = riferimentoParsed,
                                    Testo = versione
                                }
                            });

                            chiaveNode.Items.Add(new TreeViewItem
                            {
                                Header = versione,
                                Tag = new AzioneInfo
                                {
                                    Azione = AzioneTipo.Chiave,
                                    RiferimentoStringa = query,
                                    Brano = riferimentoParsed,
                                    Testo = versione
                                }
                            });
                        }
                        AvanzaStatusBar(status, statusMessaggio, ref sezioniCompletate, totaleSezioniRiferimento);
                        await Task.Yield();
                        await CediPerRenderingAsync();

                        foreach (string versione in versioniConBrano)
                        {
                            similiNode.Items.Add(new TreeViewItem
                            {
                                Header = versione,
                                Tag = new AzioneInfo
                                {
                                    Azione = AzioneTipo.BraniSimili,
                                    RiferimentoStringa = query,
                                    Brano = riferimentoParsed,
                                    Testo = versione
                                }
                            });
                        }
                        AvanzaStatusBar(status, statusMessaggio, ref sezioniCompletate, totaleSezioniRiferimento);
                        await Task.Yield();
                        await CediPerRenderingAsync();

                        foreach (string versione in versioniConBrano)
                        {
                            if (!string.IsNullOrEmpty(Funzioni.DizionarioDiVersione(versione)))
                            {
                                definizioniNode.Items.Add(new TreeViewItem
                                {
                                    Header = versione,
                                    Tag = new AzioneInfo
                                    {
                                        Azione = AzioneTipo.Definizioni,
                                        RiferimentoStringa = query,
                                        Brano = riferimentoParsed,
                                        Testo = versione
                                    }
                                });
                            }
                        }
                        if (definizioniNode.Items.Count == 0)
                        {
                            ResultsTreeView.Items.Remove(definizioniNode);
                        }
                        AvanzaStatusBar(status, statusMessaggio, ref sezioniCompletate, totaleSezioniRiferimento);
                        await Task.Yield();
                        await CediPerRenderingAsync();
                    }
                    else
                    {
                        // Keep progress advancing across sections 3, 4, 5 even when no Bible versions match
                        AvanzaStatusBar(status, statusMessaggio, ref sezioniCompletate, totaleSezioniRiferimento);
                        AvanzaStatusBar(status, statusMessaggio, ref sezioniCompletate, totaleSezioniRiferimento);
                        AvanzaStatusBar(status, statusMessaggio, ref sezioniCompletate, totaleSezioniRiferimento);
                        await CediPerRenderingAsync();
                    }

                    if (commentariConBrano.Count > 0)
                    {
                        TreeViewItem commentarioNode = new()
                        {
                            Header = Application.Current.TryFindResource("RaccogliInformazioniCommentario") as string ?? "Commentary",
                            IsExpanded = false
                        };
                        if (ResultsTreeView.Items.Count > 0)
                            ResultsTreeView.Items.Insert(1, commentarioNode);
                        else
                            ResultsTreeView.Items.Add(commentarioNode);

                        foreach (string versione in commentariConBrano)
                        {
                            commentarioNode.Items.Add(new TreeViewItem
                            {
                                Header = versione,
                                Tag = new AzioneInfo
                                {
                                    Azione = AzioneTipo.Mostra,
                                    RiferimentoStringa = query,
                                    Brano = riferimentoParsed,
                                    Testo = versione
                                }
                            });
                        }
                    }

                    // Section 6: References in collections (scan on background thread)
                    List<VoceAlberoDati> collezioniDati = await Task.Run(() =>
                    {
                        List<VoceAlberoDati> risultati = [];
                        foreach (string collezione in MainWindow.Testi.NomiVersioni(TestoTipi.Commentario | TestoTipi.Dizionario | TestoTipi.Libro))
                        {
                            Riferimento noteInCuiAppare = MainWindow.Testi.Citazioni(riferimentoParsed, collezione);
                            int count = noteInCuiAppare.Count;
                            if (count > 0)
                            {
                                List<VoceAlberoDati> vociNota = [];
                                foreach (string nota in noteInCuiAppare.Note)
                                {
                                    string header = nota.StartsWith('#') ? MainWindow.Testi.ConvertiTitoloNotaARiferimento(nota) : nota;
                                    vociNota.Add(new VoceAlberoDati(
                                        Header: header,
                                        Tag: new AzioneInfo
                                        {
                                            Azione = AzioneTipo.Nota,
                                            RiferimentoStringa = nota,
                                            Testo = collezione
                                        },
                                        Figli: []));
                                }

                                risultati.Add(new VoceAlberoDati(
                                    Header: $"{collezione} ({count})",
                                    Tag: new AzioneInfo
                                    {
                                        Azione = AzioneTipo.Mostra,
                                        Brano = noteInCuiAppare,
                                        Testo = collezione
                                    },
                                    Figli: vociNota));
                            }
                        }
                        return risultati;
                    });

                    if (collezioniDati.Count > 0)
                    {
                        TreeViewItem collezioniNode = new()
                        {
                            Header = Application.Current.TryFindResource("RaccogliInformazioniRiferimenti") as string ?? "References",
                            IsExpanded = false
                        };
                        ResultsTreeView.Items.Add(collezioniNode);
                        AggiungiVociAlbero(collezioniNode, collezioniDati);
                    }
                    AvanzaStatusBar(status, statusMessaggio, ref sezioniCompletate, totaleSezioniRiferimento);
                    await CediPerRenderingAsync();

                    // Section 7: Parallel passages (scan on background thread)
                    List<object?>? menuParalleliSnapshot = AggiornaInterfaccia.menuBraniParalleli?
                        .Select(m => m?.Tag)
                        .ToList();

                    List<VoceAlberoDati> paralleliDati = await Task.Run(() =>
                    {
                        List<VoceAlberoDati> risultati = [];
                        if (menuParalleliSnapshot is null)
                            return risultati;

                        foreach (object? tag in menuParalleliSnapshot)
                        {
                            if (tag is not InfoBraniParalleli infoBraniParalleli || infoBraniParalleli.braniParalleli == null)
                                continue;

                            for (int q = 0; q < infoBraniParalleli.braniParalleli.Count; ++q)
                            {
                                InfoBranoParallelo branoParallelo = infoBraniParalleli.braniParalleli[q];
                                for (int j = 0; j < branoParallelo.brani.Length; ++j)
                                {
                                    string riferimento = branoParallelo.brani[j];
                                    if (!string.IsNullOrEmpty(riferimento) &&
                                        MainWindow.Testi.ConvertiRiferimento(riferimento).ContieneBrano(riferimentoParsed))
                                    {
                                        bool haParalleli = false;
                                        for (int k = 0; k < branoParallelo.brani.Length; ++k)
                                        {
                                            if (k != j && !string.IsNullOrEmpty(branoParallelo.brani[k]))
                                            {
                                                haParalleli = true;
                                                break;
                                            }
                                        }

                                        if (haParalleli)
                                        {
                                            risultati.Add(new VoceAlberoDati(
                                                Header: $"{branoParallelo.titolo} ({infoBraniParalleli.nome})",
                                                Tag: new AzioneInfo
                                                {
                                                    Azione = AzioneTipo.Paralleli,
                                                    InfoBraniParalleli = infoBraniParalleli,
                                                    NBranoParallelo = q
                                                },
                                                Figli: []));
                                        }
                                    }
                                }
                            }
                        }
                        return risultati;
                    });

                    if (paralleliDati.Count > 0)
                    {
                        TreeViewItem braniParalleliNode = new()
                        {
                            Header = Application.Current.TryFindResource("RaccogliInformazioniBraniParalleli") as string ?? "Parallel Passages",
                            IsExpanded = false
                        };
                        ResultsTreeView.Items.Add(braniParalleliNode);
                        AggiungiVociAlbero(braniParalleliNode, paralleliDati);
                    }
                    AvanzaStatusBar(status, statusMessaggio, ref sezioniCompletate, totaleSezioniRiferimento);
                    await CediPerRenderingAsync();
                }
                else // parola (5 sections)
                {
                    const int totaleSezioniParola = 5;

                    // Section 1: Bible search
                    List<VoceAlberoDati> bibbieDati = await Task.Run(() => RicercaBibbieParola(query));
                    if (bibbieDati.Count > 0)
                    {
                        TreeViewItem bibbiaNode = new()
                        {
                            Header = Application.Current.TryFindResource("RaccogliInformazioniBibbia") as string ?? "Bible",
                            IsExpanded = false
                        };
                        AggiungiVociAlbero(bibbiaNode, bibbieDati);
                        ResultsTreeView.Items.Add(bibbiaNode);
                    }
                    AvanzaStatusBar(status, statusMessaggio, ref sezioniCompletate, totaleSezioniParola);
                    await CediPerRenderingAsync();

                    // Section 2: Dictionary / word note
                    List<VoceAlberoDati> noteDizionarioDati = await Task.Run(() => RicercaNoteDizionarioParola(query));
                    if (noteDizionarioDati.Count > 0)
                    {
                        TreeViewItem notaNode = new()
                        {
                            Header = Application.Current.TryFindResource("RaccogliInformazioniNota") as string ?? "Note",
                            IsExpanded = false
                        };
                        AggiungiVociAlbero(notaNode, noteDizionarioDati);
                        ResultsTreeView.Items.Add(notaNode);
                    }
                    AvanzaStatusBar(status, statusMessaggio, ref sezioniCompletate, totaleSezioniParola);
                    await CediPerRenderingAsync();

                    // Section 3: Note collections
                    List<VoceAlberoDati> collezioniNoteDati = await Task.Run(() => RicercaCollezioniNoteParola(query));
                    if (collezioniNoteDati.Count > 0)
                    {
                        TreeViewItem collezioneNode = new()
                        {
                            Header = Application.Current.TryFindResource("RaccogliInformazioniCollezione") as string ?? "Collection of notes",
                            IsExpanded = false
                        };
                        AggiungiVociAlbero(collezioneNode, collezioniNoteDati);
                        ResultsTreeView.Items.Add(collezioneNode);
                    }
                    AvanzaStatusBar(status, statusMessaggio, ref sezioniCompletate, totaleSezioniParola);
                    await CediPerRenderingAsync();

                    // Section 4: Images
                    List<string> immaginiDati = await Task.Run(() => RicercaImmaginiParola(query));
                    if (immaginiDati.Count > 0)
                    {
                        TreeViewItem immaginiNode = new()
                        {
                            Header = Application.Current.TryFindResource("RaccogliInformazioniImmagine") as string ?? "Image",
                            IsExpanded = false
                        };
                        foreach (string immagine in immaginiDati)
                        {
                            immaginiNode.Items.Add(new TreeViewItem
                            {
                                Header = Path.GetFileNameWithoutExtension(immagine),
                                Tag = new AzioneInfo
                                {
                                    Azione = AzioneTipo.Immagine,
                                    Testo = immagine
                                }
                            });
                        }
                        ResultsTreeView.Items.Add(immaginiNode);
                    }
                    AvanzaStatusBar(status, statusMessaggio, ref sezioniCompletate, totaleSezioniParola);
                    await CediPerRenderingAsync();

                    // Section 5: Bookmarks (capture snapshot on UI thread first, filter on background thread)
                    List<VoceMenuSnapshot> vociSegnalibri = CatturaSnapshotSegnalibri();
                    List<VoceAlberoDati> segnalibriDati = await Task.Run(() => FiltraSegnalibriSnapshot(vociSegnalibri, query));
                    if (segnalibriDati.Count > 0)
                    {
                        TreeViewItem segnalibroNode = new()
                        {
                            Header = Application.Current.TryFindResource("RaccogliInformazioniSegnalibro") as string ?? "Bookmark",
                            IsExpanded = false
                        };
                        AggiungiVociAlbero(segnalibroNode, segnalibriDati);
                        ResultsTreeView.Items.Add(segnalibroNode);
                    }
                    AvanzaStatusBar(status, statusMessaggio, ref sezioniCompletate, totaleSezioniParola);
                    await CediPerRenderingAsync();

                    if (ResultsTreeView.Items.Count == 0)
                    {
                        MessageBoxLPN.Show(
                            Window.GetWindow(this),
                            Application.Current.TryFindResource("RaccogliInformazioniNessunaInformazione") as string
                                ?? "No information was found about this word or words.",
                            Application.Current.TryFindResource("Errore") as string
                                ?? "Error");
                    }
                }
            }
            finally
            {
                creatingTreeView = false;
            }
        }

        private static List<VoceAlberoDati> RicercaBibbieParola(string query)
        {
            List<VoceAlberoDati> bibbie = [];

            foreach (string versione in MainWindow.Testi.NomiVersioni(TestoTipi.Bibbia))
            {
                string radice = query;
                Riferimento doveAppare = new();

                try
                {
                    radice = MainWindow.Testi.RadiceDiParola(query, versione);
                    if (string.IsNullOrEmpty(radice) || radice == "*")
                    {
                        if (MainWindow.Testi.ParoleDiRadice(query, versione).Count > 0)
                        {
                            radice = "/" + query;
                        }
                        else if (radice.IndexOfAny(['0', '1', '2', '3', '4', '5', '6', '7', '8', '9']) >= 0 &&
                                 !(radice.StartsWith('<') && radice.EndsWith('>')))
                        {
                            radice = "<" + radice + ">";
                        }
                    }
                    else
                    {
                        radice = "/" + radice;
                    }

                    doveAppare = MainWindow.Testi.Ricerca(radice, versione);
                }
                catch
                {
                    doveAppare.Clear();
                }

                int numeroVolteAppare = doveAppare.Count;
                if (numeroVolteAppare > 0)
                {
                    List<VoceAlberoDati> figliBrani = [];
                    foreach (byte[] brano in doveAppare.Brani)
                    {
                        Riferimento r = new(brano);
                        string riferimentoComeStringa = MainWindow.Testi.NormalizzaRiferimento(r);
                        figliBrani.Add(new VoceAlberoDati(
                            Header: riferimentoComeStringa,
                            Tag: new AzioneInfo
                            {
                                Azione = AzioneTipo.Mostra,
                                Brano = r,
                                RiferimentoStringa = riferimentoComeStringa,
                                Testo = versione
                            },
                            Figli: []));
                    }

                    bibbie.Add(new VoceAlberoDati(
                        Header: $"{versione} ({numeroVolteAppare.ToString(CultureInfo.CurrentCulture)})",
                        Tag: new AzioneInfo
                        {
                            Azione = AzioneTipo.Ricerca,
                            RiferimentoStringa = radice,
                            Testo = versione
                        },
                        Figli: figliBrani));
                }
            }

            return bibbie;
        }

        private static List<VoceAlberoDati> RicercaNoteDizionarioParola(string query)
        {
            List<VoceAlberoDati> noteDizionario = [];
            Riferimento testoComeRiferimento = new(false);
            testoComeRiferimento.AggiungiNotaEParole(query, []);

            foreach (string versione in MainWindow.Testi.NomiVersioni(TestoTipi.Dizionario))
            {
                string parolaDaMostrare = string.Empty;

                if (MainWindow.Testi.EsisteBrano(testoComeRiferimento, versione))
                {
                    parolaDaMostrare = query;
                }
                else
                {
                    string radice = MainWindow.Testi.RadiceDiParola(query, versione);
                    if (!string.IsNullOrEmpty(radice) && radice != "*")
                    {
                        Riferimento radiceComeRiferimento = new(false);
                        radiceComeRiferimento.AggiungiNotaEParole(radice, []);
                        if (MainWindow.Testi.EsisteBrano(radiceComeRiferimento, versione))
                        {
                            parolaDaMostrare = radice;
                        }
                    }
                }

                if (!string.IsNullOrEmpty(parolaDaMostrare))
                {
                    noteDizionario.Add(new VoceAlberoDati(
                        Header: versione,
                        Tag: new AzioneInfo
                        {
                            Azione = AzioneTipo.Nota,
                            RiferimentoStringa = parolaDaMostrare,
                            Testo = versione
                        },
                        Figli: []));
                }
            }

            return noteDizionario;
        }

        private static List<VoceAlberoDati> RicercaCollezioniNoteParola(string query)
        {
            List<VoceAlberoDati> collezioniNote = [];

            foreach (string versione in MainWindow.Testi.NomiVersioni(TestoTipi.Commentario | TestoTipi.Dizionario | TestoTipi.Libro))
            {
                Riferimento doveAppare = new() { Versetti = false };
                string radice;

                try
                {
                    radice = MainWindow.Testi.RadiceDiParola(query, versione);
                    if (string.IsNullOrEmpty(radice) || radice == "*")
                    {
                        radice = MainWindow.Testi.ParoleDiRadice(query, versione).Count > 0
                            ? "/" + query
                            : query;
                    }
                    else
                    {
                        radice = "/" + radice;
                    }

                    doveAppare = MainWindow.Testi.Ricerca(radice, versione);
                }
                catch
                {
                    doveAppare.Clear();
                }

                int numeroVolteAppare = doveAppare.Count;
                if (numeroVolteAppare > 0)
                {
                    List<VoceAlberoDati> figliNote = [];
                    foreach (string nota in doveAppare.Note)
                    {
                        string header = nota.StartsWith('#')
                            ? MainWindow.Testi.ConvertiTitoloNotaARiferimento(nota)
                            : nota;

                        figliNote.Add(new VoceAlberoDati(
                            Header: header,
                            Tag: new AzioneInfo
                            {
                                Azione = AzioneTipo.Nota,
                                RiferimentoStringa = nota,
                                Testo = versione
                            },
                            Figli: []));
                    }

                    collezioniNote.Add(new VoceAlberoDati(
                        Header: $"{versione} ({numeroVolteAppare.ToString(CultureInfo.CurrentCulture)})",
                        Tag: new AzioneInfo
                        {
                            Azione = AzioneTipo.Mostra,
                            Brano = doveAppare,
                            Testo = versione
                        },
                        Figli: figliNote));
                }
            }

            return collezioniNote;
        }

        private static List<string> RicercaImmaginiParola(string query)
        {
            List<string> immaginiUniche = [];
            Collection<string> immagini = MainWindow.Testi.Immagini(query);
            string immaginePrecedente = "-";

            foreach (string immagine in immagini)
            {
                if (immagine != immaginePrecedente)
                {
                    immaginiUniche.Add(immagine);
                    immaginePrecedente = immagine;
                }
            }

            return immaginiUniche;
        }

        private static List<VoceMenuSnapshot> CatturaSnapshotSegnalibri()
        {
            List<VoceMenuSnapshot> items = [];
            if (Application.Current.MainWindow is MainWindow mw)
            {
                ItemCollection vociMenu = mw.MenuVisualizzaSegnalibro.Items;
                for (int i = 4; i < vociMenu.Count - 2; ++i)
                {
                    if (vociMenu[i] is MenuItem vocePrincipale)
                    {
                        items.Add(CreaSnapshotMenu(vocePrincipale));
                    }
                }
            }
            return items;
        }

        private static List<VoceAlberoDati> FiltraSegnalibriSnapshot(
            IReadOnlyList<VoceMenuSnapshot> vociSegnalibri,
            string query)
        {
            List<VoceAlberoDati> segnalibri = [];
            string testoMinuscolo = query.ToLowerInvariant();

            foreach (VoceMenuSnapshot vocePrincipale in vociSegnalibri)
            {
                VoceAlberoDati? voce = ControllaSegnalibriDati(vocePrincipale, testoMinuscolo, aggiungiNodo: false);
                if (voce is not null)
                {
                    segnalibri.Add(voce);
                }
            }

            return segnalibri;
        }

        private static void ControllaSegnalibri(TreeViewItem nodo, MenuItem menuVoce, string testoDaRicercare, bool aggiungiNodo)
        {
            string headerTesto = menuVoce.Header as string
                ?? menuVoce.Header?.ToString()
                ?? string.Empty;

            bool corrisponde = headerTesto.Contains(testoDaRicercare, StringComparison.OrdinalIgnoreCase);
            bool aggiungiSottoNodi = aggiungiNodo || corrisponde;

            TreeViewItem? sottoNodo = null;

            if (aggiungiSottoNodi)
            {
                sottoNodo = new TreeViewItem
                {
                    Header = headerTesto
                };

                string riferimento = menuVoce.Tag as string ?? string.Empty;
                if (!string.IsNullOrEmpty(riferimento))
                {
                    try
                    {
                        string normalizzato = MainWindow.Testi.NormalizzaRiferimentoSegnalibro(riferimento);
                        sottoNodo.Tag = $"visualizza \"{normalizzato}\"";
                    }
                    catch
                    {
                        // Non-passage tag or invalid reference; leave Tag unset
                    }
                }

                nodo.Items.Add(sottoNodo);
            }

            List<MenuItem> sottoVoci = [.. menuVoce.Items.OfType<MenuItem>()];
            if (sottoVoci.Count > 0)
            {
                TreeViewItem contenitoreFigli = sottoNodo ?? new TreeViewItem
                {
                    Header = headerTesto
                };

                foreach (MenuItem sottoVoce in sottoVoci)
                {
                    ControllaSegnalibri(contenitoreFigli, sottoVoce, testoDaRicercare, aggiungiSottoNodi);
                }

                if (sottoNodo is null && contenitoreFigli.Items.Count > 0)
                {
                    nodo.Items.Add(contenitoreFigli);
                }
            }

            if (sottoNodo is not null && sottoNodo.Items.Count == 0 && !aggiungiSottoNodi && !corrisponde)
            {
                nodo.Items.Remove(sottoNodo);
            }
        }

        private static void AggiungiVociAlbero(TreeViewItem parent, IReadOnlyList<VoceAlberoDati> voci)
        {
            foreach (VoceAlberoDati voce in voci)
            {
                TreeViewItem item = new()
                {
                    Header = voce.Header,
                    Tag = voce.Tag
                };
                if (voce.Figli.Count > 0)
                {
                    AggiungiVociAlbero(item, voce.Figli);
                }
                parent.Items.Add(item);
            }
        }

        private static void AvanzaStatusBar(StatusTask status, string messaggio, ref int sezioniCompletate, int totaleSezioni)
        {
            sezioniCompletate++;
            double percentuale = Math.Min(100.0, sezioniCompletate * 100.0 / totaleSezioni);
            if (Application.Current?.Dispatcher is { } dispatcher && !dispatcher.CheckAccess())
            {
                dispatcher.Invoke(() => status.Update(messaggio, percent: percentuale));
            }
            else
            {
                status.Update(messaggio, percent: percentuale);
            }
        }

        private static Task CediPerRenderingAsync() =>
            Application.Current?.Dispatcher.InvokeAsync(() => { }, DispatcherPriority.Render).Task
            ?? Task.CompletedTask;

        // Handle clicking/selecting a branch or node in the TreeView
        private async void ResultsTreeView_SelectedItemChanged(object sender, RoutedPropertyChangedEventArgs<object> e)
        {
            if (e.NewValue is TreeViewItem selectedItem)
            {
                // Check if the selected node represents a specific verse/text reference to open
                if (selectedItem.Tag is AzioneInfo azione)
                {
                    if (azione.Azione == AzioneTipo.Mostra)
                    {
                        if (azione.Brano != null && azione.Brano.Count > 0 && azione.Testo != null)
                        {
                            await TextGeneratorToolView.MostraBranoInEditor(azione.Brano, azione.Testo);
                        }
                    }
                    else if (azione.Azione == AzioneTipo.Chiave)
                    {
                        if (azione.RiferimentoStringa != null && azione.Testo != null)
                        {
                            await CreaChiaveToolView.ChiaveInEditorAsync(
                            azione.RiferimentoStringa,
                            azione.Testo,
                            diParole: false,
                            nonRadiciComuni: false,
                            radiciComuni: "",
                            ordine: 0,
                            numeroMinimo: 1,
                            conRiferimenti: true
                        );
                        }
                    }
                    else if (azione.Azione == AzioneTipo.BraniSimili)
                    {
                        if (azione.RiferimentoStringa != null && azione.Testo != null)
                        {
                            await BraniSimiliToolView.BraniSimiliInEditorAsync(
                                azione.RiferimentoStringa,
                            azione.Testo,
                            nBrani: 10,
                            versetti: true
                        );
                        }
                    }
                    else if (azione.Azione == AzioneTipo.Definizioni)
                    {
                        if (azione.RiferimentoStringa != null && azione.Testo != null)
                        {
                            await MainWindow.MostraDefinizioniInEditorAsync(azione.RiferimentoStringa, azione.Testo);
                        }
                    }
                    else if (azione.Azione == AzioneTipo.Ricerca)
                    {
                        if (azione.RiferimentoStringa != null && azione.Testo != null)
                        {
                            await SearchToolView.RicercaInEditorAsync(azione.RiferimentoStringa, azione.Testo);
                        }
                    }
                    else if (azione.Azione == AzioneTipo.Nota)
                    {
                        if (azione.RiferimentoStringa != null && azione.Testo != null)
                        {
                            await MainWindow.ApriNotaInEditorAsync(azione.RiferimentoStringa, azione.Testo);
                        }
                    }
                    else if (azione.Azione == AzioneTipo.Immagine)
                    {
                        if (azione.Testo != null)
                        {
                            MainWindow.ApriNomeImmagini([azione.Testo]);
                        }
                    }
                    else if (azione.Azione == AzioneTipo.Paralleli)
                    {
                        if (azione.InfoBraniParalleli != null)
                        {
                            MainWindow.ApriBraniParalleli(azione.InfoBraniParalleli, azione.NBranoParallelo);
                        }
                    }
                }
            }
        }
    }

    public enum AzioneTipo
    {
        Mostra,
        Chiave,
        BraniSimili,
        Definizioni,
        Ricerca,
        Nota,
        Immagine,
        Paralleli
    }

    public class AzioneInfo
    {
        public AzioneTipo Azione { get; set; }
        public string? Testo { get; set; }
        public Riferimento? Brano { get; set; }
        public string? RiferimentoStringa { get; set; }
        public InfoBraniParalleli? InfoBraniParalleli { get; set; }
        public int NBranoParallelo { get; set; }
    }
}
