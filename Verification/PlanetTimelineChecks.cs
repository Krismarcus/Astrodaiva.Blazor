using System.Text.Json;
using Astrodaiva.Blazor.Integration;
using Astrodaiva.Data.Enums;
using Astrodaiva.Data.Models;

static class PlanetTimelineChecks
{
    public static void Run(Action<bool, string> check)
    {
        var date = new DateTime(2026, 9, 15);
        ExactEvent Ingress(string body, string at, string sign) => new()
        {
            EventId = body + at, Type = "ingress", BodyId = body, AtUtc = DateTimeOffset.Parse(at),
            Extra = new() { ["signId"] = JsonSerializer.SerializeToElement(sign) }
        };
        PlanetInZodiac Position(Planet planet, ZodiacSign sign, DateTime at) => new()
        {
            Planet = planet, NewZodiacSign = sign, IsZodiacTransitioning = true, TransitionTime = at
        };
        var day = new AstroEvent { Date = date, Astronomy = new() { Events = new()
        {
            Ingress("lilith", "2026-09-15T17:04:56Z", "capricorn"),
            Ingress("jupiter", "2026-09-14T21:15:00Z", "leo"),
            Ingress("selena", "2026-09-15T09:30:12Z", "libra"),
            Ingress("mercury", "2026-09-15T10:00:00Z", "virgo"),
            Ingress("jupiter", "2026-09-15T21:00:00Z", "virgo"), // Next civil day.
            new() { Type = "aspect", BodyId = "sun", TargetBodyId = "jupiter", AspectId = "square", AtUtc = DateTimeOffset.Parse("2026-09-15T06:00:00Z") },
            new() { Type = "aspect", BodyId = "moon", TargetBodyId = "selena", AspectId = "trine", AtUtc = DateTimeOffset.Parse("2026-09-15T08:00:00Z") }
        } } };
        var db = new AppDB { AstroEventsDB = new() { day } };
        var untouched = JsonSerializer.Serialize(db);
        var entries = PlanetTimelineDisplay.ForDate(db, date);
        check(entries.Count == 4 && entries.Select(e => e.LocalTime!.Value.ToString("HH:mm:ss"))
                .SequenceEqual(new[] { "00:15:00", "09:00:00", "12:30:12", "20:04:56" }),
            "Jupiter, Selena and Lilith sign changes interleave with visible aspects in Vilnius chronological order");
        check(entries.Where(e => e.EnteredSign.HasValue).Select(e => (e.Planet, e.EnteredSign))
                .SequenceEqual(new[] { (Planet.Jupiter, (ZodiacSign?)ZodiacSign.Leo), (Planet.Selena, (ZodiacSign?)ZodiacSign.Libra), (Planet.Lilith, (ZodiacSign?)ZodiacSign.Capricorn) }),
            "ingress frames use the correct planet and destination sign, and exclude other planets and dates");
        check(JsonSerializer.Serialize(db) == untouched, "the combined timeline never rewrites saved calendar or source data");

        day.Astronomy.Events.Add(day.Astronomy.Events[0]);
        check(PlanetTimelineDisplay.ForDate(db, date).Count == 4, "duplicated imported sign changes appear only once");
        day.Astronomy.Source.Events = CalendarImporter.Clone(day.Astronomy.Events);
        day.JupiterInZodiac = Position(Planet.Jupiter, ZodiacSign.Leo, date.AddMinutes(15));
        day.Astronomy.Events.RemoveAll(e => e.Type == "ingress");
        check(PlanetTimelineDisplay.ForDate(db, date).All(e => !e.EnteredSign.HasValue),
            "deleted editable ingresses cannot reappear from original source or legacy planet projections");

        day.Astronomy.Events.Add(Ingress("jupiter", "2026-09-15T08:00:00Z", "leo"));
        day.Astronomy.Overrides.Add("JupiterInZodiac");
        day.JupiterInZodiac = Position(Planet.Jupiter, ZodiacSign.Virgo, date.AddHours(15).AddMinutes(45));
        var edited = PlanetTimelineDisplay.ForDate(db, date).Single(e => e.EnteredSign.HasValue);
        check(edited.EnteredSign == ZodiacSign.Virgo && edited.LocalTime!.Value.Hour == 15 && edited.LocalTime.Value.Minute == 45,
            "manual sign/time override replaces the imported Jupiter ingress without duplicating it");
        day.JupiterInZodiac.IsZodiacTransitioning = false;
        check(PlanetTimelineDisplay.ForDate(db, date).All(e => !e.EnteredSign.HasValue),
            "turning off a manual sign change hides the imported ingress as well");

        var manual = new AstroEvent
        {
            Date = date,
            JupiterInZodiac = Position(Planet.Jupiter, ZodiacSign.Cancer, date.AddHours(8)),
            SelenaInZodiac = Position(Planet.Selena, ZodiacSign.Aries, date.AddHours(10)),
            LilithInZodiac = Position(Planet.Lilith, ZodiacSign.Pisces, date.AddHours(12))
        };
        db.AstroEventsDB = new() { manual };
        check(PlanetTimelineDisplay.ForDate(db, date).Select(e => e.LocalTime!.Value.Hour).SequenceEqual(new[] { 8, 10, 12 }),
            "manual calendar sign changes for all three requested bodies retain their saved times");
        manual.JupiterInZodiac.TransitionTime = default;
        manual.SelenaInZodiac.NewZodiacSign = (ZodiacSign)0;
        manual.LilithInZodiac.TransitionTime = date.AddDays(1);
        check(PlanetTimelineDisplay.ForDate(db, date).Count == 0, "unknown times, invalid signs and next-day transitions do not create misleading timeline entries");

        var oldIngress = Ingress("selena", "2026-09-15T12:00:00Z", "aries");
        oldIngress.Extra = null;
        day.Astronomy.Overrides.Clear();
        day.Astronomy.Events = new() { oldIngress };
        day.Astronomy.Source.Planets = new() { new() { BodyId = "selena", Transitions = new()
        {
            new() { AtUtc = oldIngress.AtUtc, ToLegacySignId = (int)ZodiacSign.Aries }
        } } };
        db.AstroEventsDB = new() { day };
        check(PlanetTimelineDisplay.ForDate(db, date).Single().EnteredSign == ZodiacSign.Aries,
            "older exact ingress events can obtain the destination sign from their matching transition");
        day.Astronomy.Events.Clear();
        check(PlanetTimelineDisplay.ForDate(db, date).Count == 0, "calculated source transitions alone never restore a deleted ingress");

        day.Date = new(2026, 10, 25);
        day.Astronomy.Events = new()
        {
            Ingress("jupiter", "2026-10-25T01:15:00Z", "cancer"),
            Ingress("jupiter", "2026-10-25T00:45:00Z", "leo")
        };
        var repeatedHour = PlanetTimelineDisplay.ForDate(db, day.Date);
        check(repeatedHour.Count == 2 && repeatedHour[0].LocalTime!.Value.ToString("HH:mm zzz") == "03:45 +03:00"
            && repeatedHour[1].LocalTime!.Value.ToString("HH:mm zzz") == "03:15 +02:00",
            "multiple same-day sign changes retain actual chronology across the repeated autumn hour");
    }
}
