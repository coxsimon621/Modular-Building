using UnityEngine;
using System.Collections.Generic;

[System.Serializable]
public class ShapeCombination
{
    [SerializeField] public Dictionary<Vector3Int, List<SurfaceType>> connections;
    public GameObject result;
}
