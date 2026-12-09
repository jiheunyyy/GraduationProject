using System;
using System.Collections.Generic;
using UnityEngine.InputSystem;

namespace ArHunt
{
    public enum DesktopCommand
    {
        BeginScan,
        Stomp,
        Flash,
        PlaceObstacle,
        PlaceSensor,
        ReleaseObstacle,
        ReleaseSensor,
        ToggleDiagnostics,
        ToggleDebug,
        Restart,
        Shuffle,
        StartRound,
    }

    public readonly struct DesktopCommandContext
    {
        public readonly bool Opening,
            Battle,
            Diagnostics,
            Paused,
            Playing,
            RecordsOpen;

        public DesktopCommandContext(
            bool opening,
            bool battle,
            bool diagnostics,
            bool paused,
            bool playing,
            bool recordsOpen = false
        )
        {
            Opening = opening;
            Battle = battle;
            Diagnostics = diagnostics;
            Paused = paused;
            Playing = playing;
            RecordsOpen = recordsOpen;
        }
    }

    /// <summary>Keyboard bindings and action availability. Application code receives commands, not keys.</summary>
    public static class DesktopCommands
    {
        public static IEnumerable<DesktopCommand> Poll(DesktopCommandContext context) =>
            Read(context, key => Keyboard.current != null && Keyboard.current[key].wasPressedThisFrame);

        public static IEnumerable<DesktopCommand> Read(DesktopCommandContext c, Func<Key, bool> pressed)
        {
            if (c.Battle || c.RecordsOpen)
                yield break;
            if (c.Opening)
            {
                // The opening screen intentionally starts with Manual pause set; BeginScanning releases it.
                if (pressed(Key.Enter))
                    yield return DesktopCommand.BeginScan;
                yield break;
            }
            if (pressed(Key.F8))
            {
                yield return DesktopCommand.ToggleDiagnostics;
                yield break;
            }
            if (c.Diagnostics || c.Paused)
                yield break;
            // Lifecycle commands take precedence; no old-round input is sent in the same frame.
            if (pressed(Key.R))
            {
                yield return DesktopCommand.Restart;
                yield break;
            }
            if (pressed(Key.N))
            {
                yield return DesktopCommand.Shuffle;
                yield break;
            }
            if (pressed(Key.Enter))
            {
                yield return DesktopCommand.StartRound;
                yield break;
            }
            if (pressed(Key.Q))
                yield return DesktopCommand.ToggleDebug;
            if (!c.Playing)
                yield break;
            if (pressed(Key.Space))
                yield return DesktopCommand.Stomp;
            if (pressed(Key.F))
                yield return DesktopCommand.Flash;
            if (pressed(Key.E))
                yield return DesktopCommand.PlaceObstacle;
            if (pressed(Key.C))
                yield return DesktopCommand.PlaceSensor;
            if (pressed(Key.X))
                yield return DesktopCommand.ReleaseObstacle;
            if (pressed(Key.V))
                yield return DesktopCommand.ReleaseSensor;
        }
    }
}
