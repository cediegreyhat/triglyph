using System;

namespace TriGlyph.Core
{
    /// <summary>
    /// Unit conversions the telemetry sources share. Windows reports several
    /// thermal properties (Win32_TemperatureProbe.CurrentReading,
    /// MSAcpi_ThermalZoneTemperature.CurrentTemperature) in tenths of a Kelvin;
    /// converting here keeps the unit contract in one tested place instead of
    /// per-source heuristics that silently disagree.
    /// </summary>
    public static class ThermalUnits
    {
        /// <summary>
        /// Tenths of a Kelvin to Celsius. Both WMI temperature properties use
        /// this scale, so the same conversion serves the probe and the ACPI
        /// thermal-zone paths.
        /// </summary>
        public static double KelvinTenthsToCelsius(double deciKelvin)
        {
            return deciKelvin / 10.0 - 273.15;
        }
    }
}