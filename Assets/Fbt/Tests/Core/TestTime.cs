namespace Fbt.Core.Tests
{
    // Tests speak in seconds so they hold for any Simulation.TickRate.
    static class TestTime
    {
        public static int Ticks(double seconds) => (int)System.Math.Round(seconds * Simulation.TickRate);

        /// <summary>Distance covered in one tick at the given speed (units per second).</summary>
        public static float PerTick(float speed) => speed * Simulation.TickDt;
    }
}
