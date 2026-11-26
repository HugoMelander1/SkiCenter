using System;
using System.Threading.Tasks;

namespace PresentationsLager.ViewModels;

public sealed partial class BokningViewModel
{
    private bool _bekraftarHelavbokning;

    public bool BekraftarHelavbokning
    {
        get => _bekraftarHelavbokning;
        set => SetProperty(ref _bekraftarHelavbokning, value);
    }

    private async Task AvbokaHelaBokningenAsync()
    {
        if (!KanHanteraBoendebokningar)
        {
            VisaBokningspostStatus(
                "Du saknar behörighet att avboka hela bokningen.",
                true);
            return;
        }

        // Samma spärr används för postavbokning och helavbokning.
        if (AvbokarPost)
            return;

        var bokning = ValdBokningIÖversikt;

        if (bokning == null)
        {
            VisaBokningspostStatus(
                "Markera en bokning att avboka.",
                true);
            return;
        }

        if (!BekraftarHelavbokning)
        {
            VisaBokningspostStatus(
                "Bekräfta först att hela den markerade bokningen ska avbokas.",
                true);
            return;
        }

        AvbokarPost = true;
        BekraftarHelavbokning = false;
        BekraftarAvbokning = false;

        VisaBokningspostStatus(
            $"Avbokar hela bokning {bokning.Bokningsnummer}...");

        try
        {
            var resultat = await _bokningsService.AvbokaBokningAsync(
                bokning.BokningID);

            if (!resultat.Lyckades)
            {
                VisaBokningspostStatus(
                    resultat.Meddelande,
                    true);
                return;
            }

            // Ett öppet formulär får inte fortsätta redigera avbokad data.
            if (_redigerarBokningId == bokning.BokningID)
            {
                RensaFormulär();
            }

            try
            {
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
                    "Kontrollera bokningen innan du gör fler ändringar.",
                    true);
            }
        }
        catch (Exception)
        {
            VisaBokningspostStatus(
                "Avbokningen kunde inte bekräftas. " +
                "Uppdatera översikten och kontrollera bokningens status " +
                "innan du försöker igen.",
                true);
        }
        finally
        {
            AvbokarPost = false;
        }
    }
}