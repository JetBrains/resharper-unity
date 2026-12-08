using System;

namespace JetBrains.Rider.Unity.Editor.NonUnity
{
  /// <summary>The modifier keys of a <see cref="DoublePressGesture"/>.</summary>
  [Flags]
  internal enum ModifierKeys
  {
    None = 0,
    Shift = 1,
    Control = 2,
    Alt = 4,
    Command = 8,
  }

  /// <summary>Detects two presses of a modifier key within an interval, such as Ctrl+Ctrl.</summary>
  /// <remarks>
  /// Only a bare press counts. The key down of another key between the presses resets the gesture.
  /// Windows and Linux give a key event for each key, see <see cref="OnKeyDown"/> and <see cref="OnKeyUp"/>.
  /// macOS gives no key event for a modifier key alone. There the presses come from the changes of the modifier keys,
  /// see <see cref="OnModifierKeysChanged"/>. The two ways share one state, so a press that comes both ways counts
  /// once.
  /// </remarks>
  internal sealed class DoublePressGesture
  {
    private const ModifierKeys AllModifierKeys =
      ModifierKeys.Shift | ModifierKeys.Control | ModifierKeys.Alt | ModifierKeys.Command;

    private readonly ModifierKeys myKey;
    private readonly double myIntervalSeconds;
    private double? myFirstPressTime;
    private bool myIsKeyHeld;
    private ModifierKeys myOtherKeysDown;

    /// <param name="key">The modifier key of the gesture. It must be one key, such as Control.</param>
    /// <param name="intervalSeconds">The longest time between the two presses.</param>
    public DoublePressGesture(ModifierKeys key, double intervalSeconds)
    {
      myKey = key;
      myIntervalSeconds = intervalSeconds;
    }

    /// <summary>Call on a key down. Returns true when this press completes the gesture.</summary>
    /// <param name="key">
    /// The modifier key that goes down. <see cref="ModifierKeys.None"/> stands for a key that is not a modifier key.
    /// </param>
    /// <param name="keysDown">The modifier keys that the key event gives.</param>
    /// <param name="canCount">Whether a bare press of the key can count for the gesture now.</param>
    /// <param name="timeSeconds">The time of the key down.</param>
    public bool OnKeyDown(ModifierKeys key, ModifierKeys keysDown, bool canCount, double timeSeconds)
    {
      if (key == ModifierKeys.None)
      {
        Reset();
        return false;
      }

      return OnModifierKeysChanged(keysDown | key, canCount, timeSeconds);
    }

    /// <summary>Call on a key up.</summary>
    /// <param name="key">
    /// The modifier key that goes up. <see cref="ModifierKeys.None"/> stands for a key that is not a modifier key.
    /// </param>
    public void OnKeyUp(ModifierKeys key)
    {
      if (key == myKey)
        myIsKeyHeld = false;
    }

    /// <summary>
    /// Call on a change of the modifier keys. The key that goes down or up is a key down or a key up. Returns true when
    /// a press of the key completes the gesture.
    /// </summary>
    /// <param name="keysDown">The modifier keys that are down now.</param>
    /// <param name="canCount">Whether a bare press of the key can count for the gesture now.</param>
    /// <param name="timeSeconds">The time of the change.</param>
    public bool OnModifierKeysChanged(ModifierKeys keysDown, bool canCount, double timeSeconds)
    {
      var otherKeysDown = keysDown & AllModifierKeys & ~myKey;
      if ((otherKeysDown & ~myOtherKeysDown) != 0)
        Reset();
      myOtherKeysDown = otherKeysDown;

      if ((keysDown & myKey) == 0)
      {
        myIsKeyHeld = false;
        return false;
      }

      // A key that stays down does not count again, such as a repeated key down
      if (myIsKeyHeld)
        return false;
      myIsKeyHeld = true;

      if (!canCount || otherKeysDown != ModifierKeys.None)
      {
        myFirstPressTime = null;
        return false;
      }

      if (myFirstPressTime.HasValue && timeSeconds - myFirstPressTime.Value <= myIntervalSeconds)
      {
        myFirstPressTime = null;
        return true;
      }

      myFirstPressTime = timeSeconds;
      return false;
    }

    /// <summary>Call on an input that is not a key, such as a click.</summary>
    public void Reset()
    {
      myFirstPressTime = null;
    }

    public void OnFocusLost()
    {
      myFirstPressTime = null;
      myIsKeyHeld = false;
      myOtherKeysDown = ModifierKeys.None;
    }
  }
}