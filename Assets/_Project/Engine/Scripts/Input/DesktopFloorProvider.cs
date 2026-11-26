using ArHunt.Core;
using UnityEngine;

namespace ArHunt
{
    /// <summary>Explicit synthetic observations for PC tests; never used to claim AR floor was observed.</summary>
    public static class DesktopFloorProvider
    {
        public static FloorGrid Create(GameSettings settings)
        {
            settings.ValidateFoundation();
            var builder = new FloorGridBuilder(
                settings.cellSize,
                settings.minimumObservationConfidence,
                settings.minimumColorConfidence,
                settings.mergeHeightTolerance
            );
            int width = Mathf.FloorToInt(settings.desktopFloorSize.x / settings.cellSize + 0.0001f);
            int depth = Mathf.FloorToInt(settings.desktopFloorSize.y / settings.cellSize + 0.0001f);
            for (int z = 0; z < depth; z++)
            for (int x = 0; x < width; x++)
                builder.Observe(
                    new Vector3(
                        (x - width / 2 + 0.5f) * settings.cellSize,
                        0,
                        (z - depth / 2 + 0.5f) * settings.cellSize
                    ),
                    new Color(.52f, .32f, .16f),
                    1,
                    1
                );
            return builder.Freeze(settings.walkableDistance, settings.boundsMargin);
        }
    }
}
