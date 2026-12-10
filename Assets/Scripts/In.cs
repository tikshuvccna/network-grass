using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

// Thin input wrapper so the prototype works with either input backend.
// When `sim` is on, the game reads the sim* fields instead of real devices (used by DemoDirector).
public static class In
{
    public static bool sim;
    public static Vector2 simMove, simLook;
    public static bool simFire, simFireDown, simSprint, simUse, simBliss, simEsc, simRestart, simCheat1, simCheat2, simAny;

    public static int simToolNumber, simToolScroll;

    public static int ToolSelection(int current, int highest)
    {
        if (highest == 0) return current;
        int number = sim ? simToolNumber : RawToolNumber();
        if (number > 0) return number <= highest + 1 ? number - 1 : current;
        float scroll = sim ? simToolScroll : RawToolScroll();
        int count = highest + 1;
        if (scroll > 0f) return (current + count - 1) % count;
        if (scroll < 0f) return (current + 1) % count;
        return current;
    }

    public static bool Confirm()
    {
        if (sim) return simAny;
#if ENABLE_INPUT_SYSTEM
        return K != null && (K.enterKey.wasPressedThisFrame || K.numpadEnterKey.wasPressedThisFrame);
#else
        return Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter);
#endif
    }

    public static bool AnyKey() => sim ? simAny : RawAny();

    public static Vector2 Move() => sim ? simMove : RawMove();
    public static Vector2 Look() => sim ? simLook : RawLook();
    public static bool Fire() => sim ? simFire : RawFire();
    public static bool FireDown() => sim ? simFireDown : RawFireDown();
    public static bool Sprint() => sim ? simSprint : RawSprint();
    public static bool Use() => sim ? simUse : RawUse();
    public static bool Bliss() => sim ? simBliss : RawBliss();
    public static bool Esc() => sim ? simEsc : RawEsc();
    public static bool Restart() => sim ? simRestart : RawRestart();
    public static bool Cheat1() => sim ? simCheat1 : RawCheat1();
    public static bool Cheat2() => sim ? simCheat2 : RawCheat2();

#if ENABLE_INPUT_SYSTEM
    static Keyboard K => Keyboard.current;
    static Mouse M => Mouse.current;

    static int RawToolNumber()
    {
        var keyboard = K;
        if (keyboard != null)
            for (int i = 0; i < 9; i++)
                if (keyboard[(Key)((int)Key.Digit1 + i)].wasPressedThisFrame) return i + 1;
        return 0;
    }
    static float RawToolScroll() => M == null ? 0f : M.scroll.ReadValue().y;

    static Vector2 RawMove()
    {
        if (K == null) return Vector2.zero;
        return new Vector2(
            (K.dKey.isPressed ? 1 : 0) - (K.aKey.isPressed ? 1 : 0),
            (K.wKey.isPressed ? 1 : 0) - (K.sKey.isPressed ? 1 : 0));
    }
    static Vector2 RawLook() => M == null ? Vector2.zero : M.delta.ReadValue() * 0.08f;
    static bool RawFire() => M != null && M.leftButton.isPressed;
    static bool RawFireDown() => M != null && M.leftButton.wasPressedThisFrame;
    static bool RawSprint() => K != null && K.leftShiftKey.isPressed;
    static bool RawUse() => K != null && K.eKey.wasPressedThisFrame;
    static bool RawBliss() => K != null && K.tabKey.wasPressedThisFrame;
    static bool RawEsc() => K != null && K.escapeKey.wasPressedThisFrame;
    static bool RawRestart() => K != null && K.rKey.wasPressedThisFrame;
    static bool RawCheat1() => K != null && K.f1Key.wasPressedThisFrame;
    static bool RawCheat2() => K != null && K.f2Key.wasPressedThisFrame;
    static bool RawAny() => (K != null && K.anyKey.wasPressedThisFrame) || (M != null && (M.leftButton.wasPressedThisFrame || M.rightButton.wasPressedThisFrame));
#else
    static int RawToolNumber()
    {
        for (int i = 0; i < 9; i++)
            if (Input.GetKeyDown((KeyCode)((int)KeyCode.Alpha1 + i))) return i + 1;
        return 0;
    }
    static float RawToolScroll() => Input.mouseScrollDelta.y;

    static Vector2 RawMove() => new Vector2(Input.GetAxisRaw("Horizontal"), Input.GetAxisRaw("Vertical"));
    static Vector2 RawLook() => new Vector2(Input.GetAxisRaw("Mouse X"), Input.GetAxisRaw("Mouse Y")) * 2f;
    static bool RawFire() => Input.GetMouseButton(0);
    static bool RawFireDown() => Input.GetMouseButtonDown(0);
    static bool RawSprint() => Input.GetKey(KeyCode.LeftShift);
    static bool RawUse() => Input.GetKeyDown(KeyCode.E);
    static bool RawBliss() => Input.GetKeyDown(KeyCode.Tab);
    static bool RawEsc() => Input.GetKeyDown(KeyCode.Escape);
    static bool RawRestart() => Input.GetKeyDown(KeyCode.R);
    static bool RawCheat1() => Input.GetKeyDown(KeyCode.F1);
    static bool RawCheat2() => Input.GetKeyDown(KeyCode.F2);
    static bool RawAny() => Input.anyKeyDown;
#endif
}
