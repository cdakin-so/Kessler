namespace Kessler
{
    /// <summary>
    /// Runtime game options, changed from the start-screen settings menu
    /// or by other systems (e.g. god-mode key). Read by PlayerShip and
    /// Asteroids at use time.
    /// </summary>
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
    public static class GameSettings
    {
        public enum MovementMode { Cartesian, Polar }
        public enum AsteroidMode { Passthrough, Collision }

        public static MovementMode Movement = MovementMode.Cartesian;
        public static AsteroidMode Asteroids = AsteroidMode.Passthrough;
        public static bool GodMode { get; set; }
    }
}