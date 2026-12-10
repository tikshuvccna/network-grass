using UnityEngine;

// Player settings from the pause menu, kept in PlayerPrefs between runs.
public static class Settings
{
    public static float Sensitivity = 1f;
    public static float Volume = 1f;
    public static bool InvertY;
    static bool loaded;

    public static void Load()
    {
        if (loaded) return;
        loaded = true;
        Sensitivity = PlayerPrefs.GetFloat("tg_sensitivity", 1f);
        Volume = PlayerPrefs.GetFloat("tg_volume", 1f);
        InvertY = PlayerPrefs.GetInt("tg_invert", 0) == 1;
        Apply();
    }

    public static void Apply() { AudioListener.volume = Mathf.Clamp01(Volume); }

    public static void Save()
    {
        PlayerPrefs.SetFloat("tg_sensitivity", Sensitivity);
        PlayerPrefs.SetFloat("tg_volume", Volume);
        PlayerPrefs.SetInt("tg_invert", InvertY ? 1 : 0);
        PlayerPrefs.Save();
    }

    // Mouse look with the player's sensitivity and invert applied. Simulated input (the demo) is left as is.
    public static Vector2 Look()
    {
        var l = In.Look();
        if (In.sim) return l;
        l *= Sensitivity;
        if (InvertY) l.y = -l.y;
        return l;
    }
}
