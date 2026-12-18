using UnityEngine;
using System.Collections.Generic;

/*
* This data type stores one possible configuration of adjacent connecting surfaces
* and the shape that the part should take on if that configuration is fulfilled.
*/
[System.Serializable]
public class ShapeCombination
{
    [SerializeField] public Dictionary<Vector3Int, SurfaceType> connections;
    public GameObject result;
}
