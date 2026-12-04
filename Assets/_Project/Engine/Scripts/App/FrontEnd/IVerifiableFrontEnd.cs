using System;
using System.IO;
using ArHunt.Core;
using UnityEngine;

namespace ArHunt
{
    /// <summary>
    /// A product front end the shared verifications can drive: they set its saved progress and its guide aside for
    /// the length of a case, and put the session back on its usual hunt target afterwards.
    /// </summary>
    public interface IVerifiableFrontEnd
    {
        /// <summary>While set, the session runs without the player's saved progress.</summary>
        bool VerificationMode { get; set; }

        /// <summary>The guide stands in front of what a verification drives, so a case turns it off.</summary>
        bool GuidesEnabled { get; set; }

        /// <summary>The hunt target the session returns to after a case that selected another.</summary>
        MonsterDefinition FallbackMonster { get; }
    }
}
