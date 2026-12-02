using System;
using FlightBuildMusic;
public static class TestPlanetSelection
{
    public static void Main()
    {
        if (!PlanetSelection.IsEarthOrMoon("Earth") || !PlanetSelection.IsEarthOrMoon("MOON")) throw new Exception("Earth/Moon should match.");
        if (PlanetSelection.IsEarthOrMoon(null) || PlanetSelection.IsEarthOrMoon("Mars") || PlanetSelection.IsEarthOrMoon("Earth2")) throw new Exception("Unexpected planet match.");
        Console.WriteLine("Planet selection passed.");
    }
}
