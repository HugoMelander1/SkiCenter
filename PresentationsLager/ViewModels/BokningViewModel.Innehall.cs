using AffarsLager;
using CommunityToolkit.Mvvm.Input;
using System;
using System.Collections.ObjectModel;
using System.Threading.Tasks;

namespace PresentationsLager.ViewModels;

public sealed partial class BokningViewModel
{
    private readonly BokningsinnehallService _bokningsinnehallService;
    private int _postLaddningId;

    public ObservableCollection<BokningspostDTO> Bokningsposter { get; }
        = new();

    public IAsyncRelayCommand AvbokaValdPostCommand { get; }

    public IAsyncRelayCommand AndraUtrustningspostCommand { get; }

    public IAsyncRelayCommand AndraSkidskolepostCommand { get; }

    // Huvudfönstrets navigering ansluter befintliga ViewModels.
    private Func<int, int, Task>? _oppnaUtrustningspostAsync;

    public Func<int, int, Task>? OppnaUtrustningspostAsync
    {
        get => _oppnaUtrustningspostAsync;
        set
        {
            _oppnaUtrustningspostAsync = value;
            AndraUtrustningspostCommand.NotifyCanExecuteChanged();
        }
    }

    private Func<int, int, Task>? _oppnaSkidskolepostAsync;

    public Func<int, int, Task>? OppnaSkidskolepostAsync
    {
        get => _oppnaSkidskolepostAsync;
        set
        {
            _oppnaSkidskolepostAsync = value;
            AndraSkidskolepostCommand.NotifyCanExecuteChanged();
        }
    }

    private BokningspostDTO? _valdBokningspost;
    public BokningspostDTO? ValdBokningspost
    {
        get => _valdBokningspost;
        set
        {
            if (SetProperty(ref _valdBokningspost, value))
            {
                // Bekräftelsen gäller bara posten som var vald när den gavs.
                BekraftarAvbokning = false;
                UppdateraPostkommandon();
            }
        }
    }

    private bool _bekraftarAvbokning;
    public bool BekraftarAvbokning
    {
        get => _bekraftarAvbokning;
        set
        {
            if (SetProperty(ref _bekraftarAvbokning, value))
            {
                AvbokaValdPostCommand.NotifyCanExecuteChanged();
            }
        }
    }

    private bool _avbokarPost;
    public bool AvbokarPost
    {
        get => _avbokarPost;
        private set
        {
            if (SetProperty(ref _avbokarPost, value))
            {
                OnPropertyChanged(nameof(KanValjaBokningspost));
                UppdateraPostkommandon();
            }
        }
    }

    private bool _oppnarUtrustningspost;
    public bool OppnarUtrustningspost
    {
        get => _oppnarUtrustningspost;
        private set
        {
            if (SetProperty(ref _oppnarUtrustningspost, value))
            {
                OnPropertyChanged(nameof(KanValjaBokningspost));
                UppdateraPostkommandon();
            }
        }
    }

    private bool _oppnarSkidskolepost;
    public bool OppnarSkidskolepost
    {
        get => _oppnarSkidskolepost;
        private set
        {
            if (SetProperty(ref _oppnarSkidskolepost, value))
            {
                OnPropertyChanged(nameof(KanValjaBokningspost));
                UppdateraPostkommandon();
            }
        }
    }

    public bool KanValjaBokningspost =>
        !AvbokarPost &&
        !OppnarUtrustningspost &&
        !OppnarSkidskolepost;

    public bool KanBegaraPostavbokning =>
    KanAvbokaPostEnligtRoll &&
    KanValjaBokningspost &&
    KanValjaBokningspost &&
    !LaddarBokningsposter &&
    ValdBokningIÖversikt != null &&
    ValdBokningspost != null &&
    Bokningsposter.Contains(ValdBokningspost) &&
    ValdBokningspost.Status == "AKTIV" &&
    ValdBokningspost.RowVersion.Length > 0 &&
    (ValdBokningspost.Radtyp == "UTRUSTNING" ||
     ValdBokningspost.Radtyp == "SKIDSKOLA" ||
     ValdBokningspost.Radtyp == "BOENDE");

    private bool _laddarBokningsposter;
    public bool LaddarBokningsposter
    {
        get => _laddarBokningsposter;
        private set
        {
            if (SetProperty(ref _laddarBokningsposter, value))
            {
                UppdateraPostkommandon();
            }
        }
    }

    private string _bokningsposterMeddelande = string.Empty;
    public string BokningsposterMeddelande
    {
        get => _bokningsposterMeddelande;
        private set => SetProperty(ref _bokningsposterMeddelande, value);
    }

    private bool _harBokningspostFel;
    public bool HarBokningspostFel
    {
        get => _harBokningspostFel;
        private set => SetProperty(ref _harBokningspostFel, value);
    }

    private void UppdateraPostkommandon()
    {
        OnPropertyChanged(nameof(KanBegaraPostavbokning));

        AvbokaValdPostCommand.NotifyCanExecuteChanged();
        AndraUtrustningspostCommand.NotifyCanExecuteChanged();
        AndraSkidskolepostCommand.NotifyCanExecuteChanged();
        _visaFaktureringsunderlagCommand?.NotifyCanExecuteChanged();
    }

    private bool KanAvbokaValdPost()
    {
        return KanBegaraPostavbokning && BekraftarAvbokning;
    }

    private bool KanAndraUtrustningspost()
    {
        return KanHanteraUtrustningsposter &&
            KanValjaBokningspost &&
            !LaddarBokningsposter &&
            OppnaUtrustningspostAsync != null &&
            ValdBokningIÖversikt != null &&
            ValdBokningspost != null &&
            Bokningsposter.Contains(ValdBokningspost) &&
            ValdBokningspost.Status == "AKTIV" &&
            ValdBokningspost.Radtyp == "UTRUSTNING";
    }

    private bool KanAndraSkidskolepost()
    {
        return KanHanteraSkidskoleposter &&
            KanValjaBokningspost &&
            !LaddarBokningsposter &&
            OppnaSkidskolepostAsync != null &&
            ValdBokningIÖversikt != null &&
            ValdBokningspost != null &&
            Bokningsposter.Contains(ValdBokningspost) &&
            ValdBokningspost.Status == "AKTIV" &&
            ValdBokningspost.Radtyp == "SKIDSKOLA";
    }

    private void VisaBokningspostStatus(
        string meddelande,
        bool harFel = false)
    {
        HarBokningspostFel = harFel;
        BokningsposterMeddelande = meddelande;
    }

    private async Task AndraUtrustningspostAsync()
    {
        if (!KanAndraUtrustningspost())
            return;

        int bokningId = ValdBokningIÖversikt!.BokningID;
        int bokningsradId = ValdBokningspost!.BokningsradID;
        var oppna = OppnaUtrustningspostAsync!;

        OppnarUtrustningspost = true;
        BekraftarAvbokning = false;
        BekraftarHelavbokning = false;

        VisaBokningspostStatus("Öppnar utrustningsposten...");

        try
        {
            await oppna(bokningId, bokningsradId);
            VisaBokningspostStatus(string.Empty);
        }
        catch (ArgumentException ex)
        {
            VisaBokningspostStatus(ex.Message, true);
        }
        catch (InvalidOperationException ex)
        {
            VisaBokningspostStatus(ex.Message, true);
        }
        catch (Exception)
        {
            VisaBokningspostStatus(
                "Utrustningsposten kunde inte öppnas. " +
                "Uppdatera översikten och försök igen.",
                true);
        }
        finally
        {
            OppnarUtrustningspost = false;
        }
    }

    private async Task AndraSkidskolepostAsync()
    {
        if (!KanAndraSkidskolepost())
            return;

        int bokningId = ValdBokningIÖversikt!.BokningID;
        int bokningsradId = ValdBokningspost!.BokningsradID;
        var oppna = OppnaSkidskolepostAsync!;

        OppnarSkidskolepost = true;
        BekraftarAvbokning = false;
        BekraftarHelavbokning = false;

        VisaBokningspostStatus("Öppnar skidskoleposten...");

        try
        {
            await oppna(bokningId, bokningsradId);
            VisaBokningspostStatus(string.Empty);
        }
        catch (ArgumentException ex)
        {
            VisaBokningspostStatus(ex.Message, true);
        }
        catch (InvalidOperationException ex)
        {
            VisaBokningspostStatus(ex.Message, true);
        }
        catch (Exception)
        {
            VisaBokningspostStatus(
                "Skidskoleposten kunde inte öppnas. " +
                "Uppdatera översikten och försök igen.",
                true);
        }
        finally
        {
            OppnarSkidskolepost = false;
        }
    }

    private async Task LaddaBokningsposterAsync()
    {
        // Ett tidigare underlag får inte visas för en annan eller uppdaterad bokning.
        StangFaktureringsunderlag();

        // Sena svar får inte ersätta innehållet för en nyvald bokning.
        int laddningId = ++_postLaddningId;
        int? bokningId = ValdBokningIÖversikt?.BokningID;

        ValdBokningspost = null;
        BekraftarAvbokning = false;
        Bokningsposter.Clear();

        VisaBokningspostStatus(string.Empty);
        LaddarBokningsposter = bokningId.HasValue;

        if (!bokningId.HasValue)
            return;

        try
        {
            var poster = await _bokningsinnehallService
                .HamtaPosterAsync(bokningId.Value);

            if (laddningId != _postLaddningId)
                return;

            foreach (var post in poster)
                Bokningsposter.Add(post);
        }
        catch (Exception)
        {
            if (laddningId == _postLaddningId)
            {
                VisaBokningspostStatus(
                    "Bokningens poster kunde inte hämtas. Välj bokningen igen.",
                    true);
            }
        }
        finally
        {
            if (laddningId == _postLaddningId)
            {
                LaddarBokningsposter = false;
            }
        }
    }

    private async Task AvbokaValdPostAsync()
    {
        if (!KanAvbokaValdPost())
            return;

        var bokning = ValdBokningIÖversikt!;
        var post = ValdBokningspost!;

        AvbokarPost = true;
        BekraftarAvbokning = false;
        VisaBokningspostStatus("Avbokar vald post...");

        try
        {
            var resultat = await _bokningsinnehallService.AvbokaPostAsync(
                bokning.BokningID,
                post.BokningsradID,
                post.RowVersion);

            if (!resultat.Lyckades)
            {
                VisaBokningspostStatus(resultat.Meddelande, true);
                return;
            }

            // Ett öppet ombokningsformulär får inte behålla gamla belopp.
            if (_redigerarBokningId == bokning.BokningID)
            {
                RensaFormulär();
            }

            try
            {
                await LaddaBetalningarAsync();
                await UppdateraOversiktAsync();
                await LaddaBokningsposterAsync();

                if (HarBokningspostFel)
                {
                    VisaBokningspostStatus(
                        resultat.Meddelande +
                        " Posterna kunde inte laddas om. Uppdatera översikten.",
                        true);
                }
                else
                {
                    VisaBokningspostStatus(resultat.Meddelande);
                }
            }
            catch (Exception)
            {
                VisaBokningspostStatus(
                    resultat.Meddelande +
                    " Översikten kunde inte uppdateras. " +
                    "Uppdatera den innan du gör fler ändringar.",
                    true);
            }
        }
        catch (Exception)
        {
            VisaBokningspostStatus(
                "Avbokningen kunde inte bekräftas. " +
                "Uppdatera översikten och kontrollera postens status innan du försöker igen.",
                true);
        }
        finally
        {
            AvbokarPost = false;
        }
    }
}
