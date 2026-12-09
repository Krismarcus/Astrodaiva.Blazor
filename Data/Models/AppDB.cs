using System.Collections.ObjectModel;
using Astrodaiva.Data.Enums;

namespace Astrodaiva.Data.Models
{
    public class AppDB
    {
        public bool ShowExactEvents { get; set; }
        public bool ShowAspectSymbols { get; set; }
        public HashSet<ActivitySymbol> HiddenActivities { get; set; } = new();
        public List<int> HiddenYears { get; set; } = new();
        public List<AstroEvent> AstronomyContext { get; set; } = new();
        public ObservableCollection<AstroEvent> AstroEventsDB { get; set; }
        public ObservableCollection<PlanetInZodiacDetails> PlanetInZodiacsDB { get; set; }
        public ObservableCollection<PlanetInRetrogradeDetails> PlanetInRetrogradeDetailsDB { get; set; }
        public ObservableCollection<MoonDayDetails> MoonDayDetailsDB { get; set; }
    }
}
