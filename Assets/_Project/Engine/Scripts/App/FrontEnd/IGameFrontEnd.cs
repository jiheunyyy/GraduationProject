using System;
using System.IO;
using ArHunt.Core;
using UnityEngine;

namespace ArHunt
{
    /// <summary>Optional product front end. The shared flow still owns scan preparation and gameplay HUD.</summary>
    public interface IGameFrontEnd
    {
        void DrawHome(float width, float height);
    }
}
