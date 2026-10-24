using TPArch.Core.Geometry;
using TPArch.Core.Settings;
using TPArch.Core.Walls;

namespace TPArch.Core.Tests.Walls
{
    internal static class WallTestData
    {
        public static Vector2 P(double x, double y) => new Vector2(x, y);

        public static ProjectSettings NewSettings() => new ProjectSettings();

        public static Wall Straight(double length, double thickness, string justification, double height = 3200)
        {
            var template = new WallTemplate
            {
                Thickness = thickness,
                Justification = justification,
                ManualHeight = true,
                ManualHeightValue = height,
                Finishes = new WallFinishes(),
            };
            return template.CreateWall(new[] { P(0, 0), P(length, 0) }, false, NewSettings());
        }
    }
}
