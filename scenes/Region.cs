using System;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using Godot;
using MergedCells.Core;

namespace MergedCells;

// Whether the device is somewhere the online features are offered, read without contacting anything or asking a
// permission. Windows shares one time zone between Switzerland, Germany and others, so there it's the chosen country
public static class Region
{
    public static bool OffersOnline()
    {
        var config = GameConfigFile.Current.Privacy;
        if (OperatingSystem.IsWindows())
        {
            return config.OnlineCountries.Contains(WindowsCountry());
        }
        // .NET keeps the zone it first read, and "Check again" needs the one set now
        TimeZoneInfo.ClearCachedData();
        return config.OnlineTimeZones.Contains(TimeZoneInfo.Local.Id);
    }

    private static string WindowsCountry()
    {
        var name = new StringBuilder(16);
        return GetUserDefaultGeoName(name, name.Capacity) > 0 ? name.ToString() : "";
    }

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)]
    private static extern int GetUserDefaultGeoName(StringBuilder geoName, int geoNameCount);
}
