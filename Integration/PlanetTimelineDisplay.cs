using System.Text.Json;
using Astrodaiva.Data.Enums;
using Astrodaiva.Data.Models;

namespace Astrodaiva.Blazor.Integration;

public static class PlanetTimelineDisplay
{
    private static readonly Planet[] SignChangePlanets = { Planet.Jupiter, Planet.Selena, Planet.Lilith };

    public static List<PlanetTimelineEntry> ForDate(AppDB db, DateTime date)
    {
        var entries = AspectDisplay.ForDate(db, date)
            .Select(e => new PlanetTimelineEntry(e.Planet1, e.AtUtc, e.Planet2, e.AspectSymbol)).ToList();
        var (start, end) = CalendarDisplay.Bounds(date, CalendarImporter.Vilnius);

        foreach (var day in db.AstroEventsDB.Where(day => day.Date.Date == date.Date))
        {
            if (day.Astronomy is not null)
            {
                // Editable events (including manual overrides) are authoritative: never revive deleted ingresses.
                foreach (var e in CalendarDisplay.EffectiveEvents(day).Where(e => e.Type == "ingress" && e.AtUtc >= start && e.AtUtc < end))
                {
                    var planet = (Planet)Array.IndexOf(CalendarImporter.BodyIds, e.BodyId);
                    if (SignChangePlanets.Contains(planet) && EnteredSign(e, day, planet) is { } sign)
                        entries.Add(new(planet, e.AtUtc, EnteredSign: sign));
                }
                continue;
            }

            foreach (var planet in SignChangePlanets)
            {
                var position = Position(day, planet);
                if (position is not { IsZodiacTransitioning: true } || position.TransitionTime == default
                    || !Enum.IsDefined(position.NewZodiacSign)) continue;
                var local = DateTime.SpecifyKind(position.TransitionTime, DateTimeKind.Unspecified);
                if (CalendarImporter.Vilnius.IsInvalidTime(local) || CalendarImporter.Vilnius.IsAmbiguousTime(local)) continue;
                var at = new DateTimeOffset(local, CalendarImporter.Vilnius.GetUtcOffset(local));
                if (at >= start && at < end)
                    entries.Add(new(planet, at, EnteredSign: position.NewZodiacSign));
            }
        }

        return entries.Distinct().OrderBy(e => e.AtUtc ?? DateTimeOffset.MaxValue).ToList();
    }

    private static ZodiacSign? EnteredSign(ExactEvent e, AstroEvent day, Planet planet)
    {
        if (e.Extra?.TryGetValue("toLegacySignId", out var numeric) == true && numeric.ValueKind == JsonValueKind.Number
            && numeric.TryGetInt32(out var id) && Enum.IsDefined((ZodiacSign)id)) return (ZodiacSign)id;
        if (e.Extra?.TryGetValue("signId", out var named) == true && named.ValueKind == JsonValueKind.String
            && Enum.TryParse<ZodiacSign>(named.GetString(), true, out var sign) && Enum.IsDefined(sign)) return sign;

        // Older imported events can omit the sign but retain the matching calculated transition.
        var transition = day.Astronomy!.Source.Planets.FirstOrDefault(p => p.BodyId == e.BodyId)?.Transitions
            .FirstOrDefault(t => CalendarImporter.Round(t.AtUtc) == CalendarImporter.Round(e.AtUtc));
        if (transition is not null && Enum.IsDefined((ZodiacSign)transition.ToLegacySignId))
            return (ZodiacSign)transition.ToLegacySignId;

        var position = Position(day, planet);
        if (position is { IsZodiacTransitioning: true } && Enum.IsDefined(position.NewZodiacSign)
            && position.TransitionTime == TimeZoneInfo.ConvertTime(e.AtUtc, CalendarImporter.Vilnius).DateTime)
            return position.NewZodiacSign;
        return null;
    }

    private static PlanetInZodiac? Position(AstroEvent day, Planet planet) => planet switch
    {
        Planet.Jupiter => day.JupiterInZodiac,
        Planet.Selena => day.SelenaInZodiac,
        Planet.Lilith => day.LilithInZodiac,
        _ => null
    };
}

public sealed record PlanetTimelineEntry(Planet Planet, DateTimeOffset? AtUtc,
    Planet? OtherPlanet = null, AspectSymbol? Aspect = null, ZodiacSign? EnteredSign = null)
{
    public DateTimeOffset? LocalTime => AtUtc is { } at ? TimeZoneInfo.ConvertTime(at, CalendarImporter.Vilnius) : null;
}
