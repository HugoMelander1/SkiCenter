using AffarsLager;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Threading.Tasks;

namespace PresentationsLager.ViewModels;

public sealed class BetalningsViewModel : ObservableObject
{
    private readonly BetalningsService _service;
    private readonly int _anvandareId;
    private readonly InloggadAnvandare? _inloggadAnvandare;

    private List<BetalningsRadDTO> _alla = new();
    private int? _bokningId;

    public event Action? DataUppdaterad;

    public IReadOnlyList<BetalningsRadDTO> AllaBetalningar => _alla;

    public ObservableCollection<BetalningsRadDTO> Betalningar { get; } = new();

    public IAsyncRelayCommand LaddaCommand { get; }
    public IAsyncRelayCommand MarkeraBetaldCommand { get; }
    public IAsyncRelayCommand SkapaBetalningspostCommand { get; }
    public IAsyncRelayCommand AngraBetalningCommand { get; }

    public bool KanRegistreraBetalningar =>
        HarBehorighet(Behorighet.RegistreraBetalningar);

    public bool KanLasaBetalningar =>
        HarBehorighet(Behorighet.LasaBokningar);

    private bool HarBehorighet(Behorighet behorighet)
    {
        return _inloggadAnvandare != null &&
            _anvandareId > 0 &&
            BehorighetsRegler.HarBehorighet(
                _inloggadAnvandare.Roll,
                behorighet);
    }

    public BetalningsViewModel(
        BetalningsService service,
        InloggadAnvandare? anvandare)
    {
        _service = service;
        _inloggadAnvandare = anvandare;
        _anvandareId = anvandare?.AnvandareID ?? 0;

        LaddaCommand = new AsyncRelayCommand(
            LaddaAsync,
            () => KanLasaBetalningar && !Arbetar);

        MarkeraBetaldCommand = new AsyncRelayCommand(
            MarkeraAsync,
            KanBetala);

        SkapaBetalningspostCommand = new AsyncRelayCommand(
            SkapaPostAsync,
            KanSkapaPost);

        AngraBetalningCommand = new AsyncRelayCommand(
            AngraBetalningAsync,
            KanAngraBetalning);
    }

    private BetalningsRadDTO? _vald;

    public BetalningsRadDTO? ValdBetalning
    {
        get => _vald;
        set
        {
            if (!SetProperty(ref _vald, value))
                return;

            ExternReferens = "";
            Kommentar = "";
            BetalningBekraftad = false;
            Angringsorsak = "";
            AngringBekraftad = false;

            OnPropertyChanged(nameof(KanForberedaFullbetalning));
            OnPropertyChanged(nameof(KanVisaRattelse));

            UppdateraKommandon();
        }
    }

    public bool KanForberedaFullbetalning =>
        KanRegistreraBetalningar &&
        Betalningar.Any(p => p.KanSkapaBetalningspost);

    public bool KanVisaRattelse =>
        KanRegistreraBetalningar &&
        ValdBetalning?.KanAngraBetalning == true;

    private string _referens = "";

    public string ExternReferens
    {
        get => _referens;
        set => SetProperty(ref _referens, value);
    }

    private string _kommentar = "";

    public string Kommentar
    {
        get => _kommentar;
        set => SetProperty(ref _kommentar, value);
    }

    private string _meddelande = "Välj en bokning i listan ovan.";

    public string Meddelande
    {
        get => _meddelande;
        private set => SetProperty(ref _meddelande, value);
    }

    private bool _bekraftad;

    public bool BetalningBekraftad
    {
        get => _bekraftad;
        set
        {
            if (SetProperty(ref _bekraftad, value))
                UppdateraKommandon();
        }
    }

    private bool _arbetar;

    public bool Arbetar
    {
        get => _arbetar;
        private set
        {
            if (SetProperty(ref _arbetar, value))
                UppdateraKommandon();
        }
    }

    private string _angringsorsak = "";

    public string Angringsorsak
    {
        get => _angringsorsak;
        set
        {
            if (SetProperty(ref _angringsorsak, value))
                UppdateraKommandon();
        }
    }

    private bool _angringBekraftad;

    public bool AngringBekraftad
    {
        get => _angringBekraftad;
        set
        {
            if (SetProperty(ref _angringBekraftad, value))
                UppdateraKommandon();
        }
    }

    private DateTime? _forfallodatum;

    public DateTime? NyttForfallodatum
    {
        get => _forfallodatum;
        set
        {
            if (SetProperty(ref _forfallodatum, value))
                UppdateraKommandon();
        }
    }

    private bool KanAngraBetalning()
    {
        return KanRegistreraBetalningar &&
            !Arbetar &&
            _anvandareId > 0 &&
            ValdBetalning?.KanAngraBetalning == true &&
            ValdBetalning.BokningID == _bokningId &&
            AngringBekraftad &&
            !string.IsNullOrWhiteSpace(Angringsorsak) &&
            Angringsorsak.Trim().Length <= 250;
    }

    private bool KanBetala()
    {
        return KanRegistreraBetalningar &&
            !Arbetar &&
            _anvandareId > 0 &&
            BetalningBekraftad &&
            ValdBetalning?.KanMarkerasBetald == true &&
            ValdBetalning.BokningID == _bokningId;
    }

    private bool KanSkapaPost()
    {
        return KanRegistreraBetalningar &&
            !Arbetar &&
            _anvandareId > 0 &&
            KanForberedaFullbetalning &&
            NyttForfallodatum.HasValue;
    }

    public void VisaBokning(int? bokningId)
    {
        _bokningId = bokningId;
        NyttForfallodatum = null;

        Filtrera();

        Meddelande = bokningId.HasValue
            ? ""
            : "Välj en bokning i listan ovan.";
    }

    private void Filtrera()
    {
        ValdBetalning = null;
        Betalningar.Clear();

        if (_bokningId.HasValue)
        {
            foreach (var rad in _alla.Where(p =>
                p.BokningID == _bokningId.Value))
            {
                Betalningar.Add(rad);
            }
        }

        OnPropertyChanged(nameof(KanForberedaFullbetalning));
        UppdateraKommandon();
    }

    private void UppdateraKommandon()
    {
        LaddaCommand.NotifyCanExecuteChanged();
        MarkeraBetaldCommand.NotifyCanExecuteChanged();
        SkapaBetalningspostCommand.NotifyCanExecuteChanged();
        AngraBetalningCommand.NotifyCanExecuteChanged();
    }

    private async Task HamtaAsync()
    {
        var lista = await _service.HamtaBetalningarAsync();

        _alla = lista;

        Filtrera();
        DataUppdaterad?.Invoke();
    }

    public async Task LaddaAsync()
    {
        if (!KanLasaBetalningar)
        {
            _alla = new();
            Filtrera();
            DataUppdaterad?.Invoke();

            Meddelande =
                "Du saknar behörighet att läsa betalningarna.";

            return;
        }

        if (Arbetar)
            return;

        Arbetar = true;

        // Dölj gamla uppgifter om omladdningen misslyckas.
        _alla = new();
        Filtrera();
        DataUppdaterad?.Invoke();

        try
        {
            await HamtaAsync();

            Meddelande = "Betalningsuppgifterna är uppdaterade.";
        }
        catch (Exception)
        {
            Meddelande =
                "Betalningar kunde inte hämtas. " +
                "Tryck på Uppdatera betalningar.";
        }
        finally
        {
            Arbetar = false;
        }
    }

    private async Task MarkeraAsync()
    {
        if (!KanBetala())
            return;

        var post = ValdBetalning!;
        string referens = ExternReferens;
        string kommentar = Kommentar;

        Arbetar = true;
        BetalningBekraftad = false;

        try
        {
            await _service.MarkeraSomBetaldAsync(
                post.BetalningspostID!.Value,
                _anvandareId,
                referens,
                kommentar);

            await UppdateraEfterSparningAsync(
                $"Bokning {post.Bokningsnummer}: " +
                $"{post.Belopp:N2} kr registrerat som betalt.");
        }
        catch (InvalidOperationException ex)
        {
            Meddelande = ex.Message;
        }
        catch (Exception)
        {
            Meddelande =
                "Registreringen kunde inte bekräftas. " +
                "Uppdatera och kontrollera innan du försöker igen.";
        }
        finally
        {
            Arbetar = false;
        }
    }

    private async Task AngraBetalningAsync()
    {
        if (!KanAngraBetalning())
            return;

        var post = ValdBetalning!;
        string motivering = Angringsorsak.Trim();

        Arbetar = true;
        AngringBekraftad = false;
        BetalningBekraftad = false;
        Meddelande = "Betalningsregistreringen rättas...";

        try
        {
            await _service.AngraBetalningsregistreringAsync(
                post.BetalningspostID!.Value,
                _anvandareId,
                motivering);

            await UppdateraEfterSparningAsync(
                $"Betalningsregistreringen på {post.Belopp:N2} kr " +
                $"för bokning {post.Bokningsnummer} har ångrats. " +
                "Rättelsen är sparad i historiken.");
        }
        catch (ArgumentException ex)
        {
            Meddelande = ex.Message;
        }
        catch (InvalidOperationException ex)
        {
            Meddelande = ex.Message;
        }
        catch (Exception)
        {
            Meddelande =
                "Rättelsen kunde inte bekräftas. " +
                "Uppdatera betalningarna och kontrollera statusen " +
                "innan du försöker igen.";
        }
        finally
        {
            Arbetar = false;
        }
    }

    private async Task SkapaPostAsync()
    {
        if (!KanSkapaPost())
            return;

        int id = _bokningId!.Value;
        var datum = DateOnly.FromDateTime(NyttForfallodatum!.Value);

        Arbetar = true;

        try
        {
            await _service.SkapaFullbetalningspostAsync(
                id,
                datum,
                _anvandareId);

            await UppdateraEfterSparningAsync(
                "Betalningsposten har skapats. " +
                "Den är ännu inte markerad som betald.");
        }
        catch (InvalidOperationException ex)
        {
            Meddelande = ex.Message;
        }
        catch (Exception)
        {
            Meddelande =
                "Resultatet kunde inte bekräftas. " +
                "Uppdatera innan du försöker igen.";
        }
        finally
        {
            Arbetar = false;
        }
    }

    private async Task UppdateraEfterSparningAsync(string bekraftelse)
    {
        try
        {
            await HamtaAsync();
            Meddelande = bekraftelse;
        }
        catch (Exception)
        {
            _alla = new();

            Filtrera();
            DataUppdaterad?.Invoke();

            Meddelande = bekraftelse +
                " Listan kunde inte uppdateras. " +
                "Tryck på Uppdatera betalningar.";
        }
    }
}