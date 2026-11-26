using AffärsLager.DTO;
using CommunityToolkit.Mvvm.Input;
using System;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace PresentationsLager.ViewModels;

// Del av samma BokningViewModel, inte en separat ViewModel.
public sealed partial class BokningViewModel
{
    private AsyncRelayCommand? _visaFaktureringsunderlagCommand;
    private RelayCommand? _stangFaktureringsunderlagCommand;
    private AsyncRelayCommand? _sparaFaktureringsunderlagCommand;

    private int _underlagsLaddningId;
    private int _sparadUnderlagsLaddningId = -1;

    private readonly Dictionary<int, Guid> _underlagsBegaran = new();

    // Kommandona skapas vid första användning; konstruktorn behöver inte ändras.
    public IAsyncRelayCommand VisaFaktureringsunderlagCommand =>
        _visaFaktureringsunderlagCommand ??= new AsyncRelayCommand(
            VisaFaktureringsunderlagAsync,
            KanVisaFaktureringsunderlag);

    public IRelayCommand StangFaktureringsunderlagCommand =>
        _stangFaktureringsunderlagCommand ??= new RelayCommand(
            StangFaktureringsunderlag,
            () => !SpararFaktureringsunderlag);

    public IAsyncRelayCommand SparaFaktureringsunderlagCommand =>
        _sparaFaktureringsunderlagCommand ??= new AsyncRelayCommand(
            SparaFaktureringsunderlagAsync,
            KanSparaFaktureringsunderlag);

    private bool _visarFaktureringsunderlag;
    public bool VisarFaktureringsunderlag
    {
        get => _visarFaktureringsunderlag;
        private set
        {
            if (SetProperty(ref _visarFaktureringsunderlag, value))
            {
                OnPropertyChanged(nameof(KanRedigeraVidUnderlag));
                UppdateraUnderlagskommandon();
            }
        }
    }

    public bool KanRedigeraVidUnderlag =>
        !VisarFaktureringsunderlag;

    private bool _laddarFaktureringsunderlag;
    public bool LaddarFaktureringsunderlag
    {
        get => _laddarFaktureringsunderlag;
        private set
        {
            if (SetProperty(ref _laddarFaktureringsunderlag, value))
                UppdateraUnderlagskommandon();
        }
    }

    private bool _spararFaktureringsunderlag;
    public bool SpararFaktureringsunderlag
    {
        get => _spararFaktureringsunderlag;
        private set
        {
            if (SetProperty(ref _spararFaktureringsunderlag, value))
            {
                OnPropertyChanged(nameof(SparaUnderlagKnappText));
                UppdateraUnderlagskommandon();
            }
        }
    }

    public string SparaUnderlagKnappText =>
        SpararFaktureringsunderlag
            ? "Sparar..."
            : "Spara underlag";

    private FaktureringsunderlagDTO? _faktureringsunderlag;
    public FaktureringsunderlagDTO? Faktureringsunderlag
    {
        get => _faktureringsunderlag;
        private set
        {
            if (SetProperty(ref _faktureringsunderlag, value))
            {
                OnPropertyChanged(nameof(FaktureringsunderlagVarning));
                UppdateraUnderlagskommandon();
            }
        }
    }

    private string _faktureringsunderlagFel = string.Empty;
    public string FaktureringsunderlagFel
    {
        get => _faktureringsunderlagFel;
        private set => SetProperty(ref _faktureringsunderlagFel, value);
    }

    private string _faktureringsunderlagStatus = string.Empty;
    public string FaktureringsunderlagStatus
    {
        get => _faktureringsunderlagStatus;
        private set => SetProperty(ref _faktureringsunderlagStatus, value);
    }

    public string FaktureringsunderlagVarning
    {
        get
        {
            var underlag = Faktureringsunderlag;

            if (underlag == null)
                return string.Empty;

            string varning = underlag.MomsKomplett
                ? string.Empty
                : "Momssats saknas för avbeställningsskyddet. " +
                  "Total moms och belopp exklusive moms kan inte fastställas.";

            if (underlag.DifferensMotSparatTotalbelopp != 0m)
            {
                varning +=
                    (varning.Length > 0
                        ? Environment.NewLine
                        : string.Empty) +
                    $"Underlaget avviker med " +
                    $"{underlag.DifferensMotSparatTotalbelopp:N2} kr " +
                    "från betalningsplanen. " +
                    "Kontrollera bokningen innan fortsatt hantering.";
            }

            return varning;
        }
    }

    private void UppdateraUnderlagskommandon()
    {
        _visaFaktureringsunderlagCommand?.NotifyCanExecuteChanged();
        _stangFaktureringsunderlagCommand?.NotifyCanExecuteChanged();
        _sparaFaktureringsunderlagCommand?.NotifyCanExecuteChanged();
    }

    private bool KanVisaFaktureringsunderlag() =>
        KanLasaFaktureringsunderlag &&
        !SpararFaktureringsunderlag &&
        KanValjaBokningspost &&
        !LaddarBokningsposter &&
        ValdBokningIÖversikt != null &&
        ValdBokningIÖversikt.Status != "AVBOKAD";

    private async Task VisaFaktureringsunderlagAsync()
    {
        if (!KanVisaFaktureringsunderlag())
            return;

        int bokningId = ValdBokningIÖversikt!.BokningID;
        int laddningId = ++_underlagsLaddningId;

        Faktureringsunderlag = null;
        FaktureringsunderlagFel = string.Empty;
        FaktureringsunderlagStatus = string.Empty;
        VisarFaktureringsunderlag = true;
        LaddarFaktureringsunderlag = true;

        try
        {
            var underlag = await _bokningsinnehallService
                .HamtaFaktureringsunderlagAsync(bokningId);

            if (laddningId == _underlagsLaddningId &&
                ValdBokningIÖversikt?.BokningID == bokningId)
            {
                Faktureringsunderlag = underlag;
            }
        }
        catch (Exception ex)
        {
            if (laddningId == _underlagsLaddningId)
            {
                FaktureringsunderlagFel =
                    ex is ArgumentException ||
                    ex is InvalidOperationException
                        ? ex.Message
                        : "Underlaget kunde inte hämtas. " +
                          "Stäng och försök igen.";
            }
        }
        finally
        {
            if (laddningId == _underlagsLaddningId)
                LaddarFaktureringsunderlag = false;
        }
    }

    private bool KanSparaFaktureringsunderlag() =>
        KanLasaFaktureringsunderlag &&
        VisarFaktureringsunderlag &&
        !LaddarFaktureringsunderlag &&
        !SpararFaktureringsunderlag &&
        _inloggadAnvandare != null &&
        _inloggadAnvandare.AnvandareID > 0 &&
        Faktureringsunderlag != null &&
        Faktureringsunderlag.MomsKomplett &&
        Faktureringsunderlag.DifferensMotSparatTotalbelopp == 0m &&
        Faktureringsunderlag.BokningID ==
            ValdBokningIÖversikt?.BokningID &&
        _sparadUnderlagsLaddningId != _underlagsLaddningId &&
        (Faktureringsunderlag.Bokningsstatus == "BEKRAFTAD" ||
         Faktureringsunderlag.Bokningsstatus == "INCHECKAD" ||
         Faktureringsunderlag.Bokningsstatus == "SLUTFORD");

    private async Task SparaFaktureringsunderlagAsync()
    {
        if (!KanSparaFaktureringsunderlag())
            return;

        int bokningId = Faktureringsunderlag!.BokningID;
        int laddningId = _underlagsLaddningId;

        if (!_underlagsBegaran.TryGetValue(
            bokningId, out Guid begaranId))
        {
            begaranId = Guid.NewGuid();
            _underlagsBegaran.Add(bokningId, begaranId);
        }

        SpararFaktureringsunderlag = true;
        FaktureringsunderlagFel = string.Empty;
        FaktureringsunderlagStatus = string.Empty;

        try
        {
            var resultat = await _bokningsinnehallService
                .SparaFaktureringsunderlagAsync(
                    bokningId,
                    _inloggadAnvandare!.AnvandareID,
                    begaranId);

            _underlagsBegaran.Remove(bokningId);

            if (laddningId != _underlagsLaddningId ||
                ValdBokningIÖversikt?.BokningID != bokningId)
            {
                return;
            }

            _sparadUnderlagsLaddningId = laddningId;

            FaktureringsunderlagStatus =
                $"Underlag {resultat.Underlagsnummer}, " +
                $"version {resultat.Version}, " +
                "är sparat från aktuella databasuppgifter. " +
                "Förhandsvisningen ovan är inte en läsning " +
                "av det sparade underlaget.";
        }
        catch (Exception ex)
        {
            // Behåll begärans ID om svaret är osäkert; återförsöket ska inte skapa en kopia.
            if (laddningId == _underlagsLaddningId)
            {
                FaktureringsunderlagFel =
                    ex is ArgumentException ||
                    ex is InvalidOperationException
                        ? ex.Message
                        : "Sparningen kunde inte bekräftas. " +
                          "Försök igen i samma appinstans " +
                          "för att kontrollera samma sparbegäran.";
            }
        }
        finally
        {
            SpararFaktureringsunderlag = false;
        }
    }

    private void StangFaktureringsunderlag()
    {
        RensaSparadeUnderlag();
        // Ignorera sena databassvar efter stängning eller byte av bokning.
        ++_underlagsLaddningId;

        VisarFaktureringsunderlag = false;
        LaddarFaktureringsunderlag = false;
        Faktureringsunderlag = null;
        FaktureringsunderlagFel = string.Empty;
        FaktureringsunderlagStatus = string.Empty;
    }
}