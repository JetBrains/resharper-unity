namespace JetBrains.Rider.Unity.Editor.NonUnity
{
  internal sealed class DoublePressGesture
  {
    private readonly double myIntervalSeconds;
    private double? myFirstPressTime;
    private bool myIsKeyHeld;

    public DoublePressGesture(double intervalSeconds)
    {
      myIntervalSeconds = intervalSeconds;
    }

    /// <summary>Call on a key down. Returns true when this press completes the gesture.</summary>
    public bool OnKeyDown(bool countsForGesture, double timeSeconds)
    {
      if (myIsKeyHeld)
        return false;
      myIsKeyHeld = true;

      if (!countsForGesture)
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

    public void OnKeyUp()
    {
      myIsKeyHeld = false;
    }

    public void Reset()
    {
      myFirstPressTime = null;
    }

    public void OnFocusLost()
    {
      myFirstPressTime = null;
      myIsKeyHeld = false;
    }
  }
}