namespace ColdWatch.Application.Alerts.Services;

/// <summary>Piece 7: "The API refuses if the latest reading is still out of range."</summary>
public static class AlertResolveRules
{
    public static bool IsStillOutOfRange(
        string condition,
        decimal thresholdMargin,
        decimal? ambientMinC,
        decimal? ambientMaxC,
        decimal? latestTemperatureC)
    {
        if (latestTemperatureC is null)
            return false; // no reading: let the human decide

        return condition switch
        {
            "Heat" when ambientMaxC is not null =>
                latestTemperatureC >= ambientMaxC - thresholdMargin,

            "Cold" when ambientMinC is not null =>
                latestTemperatureC <= ambientMinC + thresholdMargin,

            _ => false
        };
    }
}