using UnityEngine;

public static class Clouds
{
    public static void Apply(Material sky)
    {
        sky.SetTexture("_Clouds", Resources.Load<Texture2D>("DayClouds"));
    }
}
