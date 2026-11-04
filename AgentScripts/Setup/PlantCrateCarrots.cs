using System.Linq;
using MoleHunt.Prototype.Core;
using UnityEditor;
using UnityEngine;
using Object=UnityEngine.Object;

public static class PlantCrateCarrots
{
    public static object Apply()
    {
        var d=AssetDatabase.LoadAssetAtPath<InteractiveObjectDefinition>("Assets/_Project/Prototype/Settings/Objects/Object Basket.asset");
        var source=Object.Instantiate(d.fruitPrefab); source.transform.localScale*=d.foodScale;
        try
        {
            var renderers=source.GetComponentsInChildren<Renderer>(); var bounds=renderers[0].bounds;
            foreach(var r in renderers)bounds.Encapsulate(r.bounds);
            var container=Quaternion.Euler(0,d.containerYaw,0);
            var centres=new[]{new Vector3(-.078f,.102f,-.018f),new Vector3(0,.105f,.024f),new Vector3(.078f,.100f,-.010f)};
            var tilts=new[]{new Vector3(4,-7,-95),new Vector3(-5,9,-86),new Vector3(3,-4,-92)};
            float crateScale = d.height / .16f;
            d.stockPositions=new Vector3[3]; d.stockEulerAngles=new Vector3[3]; d.containerFillHeight=.13f * crateScale;
            for(int i=0;i<3;i++)
            {
                var rotation=container*Quaternion.Euler(tilts[i]);
                d.stockPositions[i]=container*(centres[i]*crateScale)-rotation*bounds.center;
                d.stockEulerAngles[i]=(rotation*Quaternion.Inverse(container)).eulerAngles;
            }
            EditorUtility.SetDirty(d); AssetDatabase.SaveAssetIfDirty(d);
            return new {positions=d.stockPositions.Select(p=>p.ToString("F6")).ToArray(),angles=d.stockEulerAngles.Select(p=>p.ToString("F5")).ToArray()};
        }
        finally { Object.DestroyImmediate(source); }
    }
}
