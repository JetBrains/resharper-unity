using JetBrains.Rider.Unity.Editor.NonUnity;
using Xunit;

namespace JetBrains.Rider.Unity.Editor.Tests;

public class DoublePressGestureTest
{
  private const ModifierKeys Control = ModifierKeys.Control;
  private const ModifierKeys Shift = ModifierKeys.Shift;
  private const ModifierKeys Command = ModifierKeys.Command;
  private const ModifierKeys None = ModifierKeys.None;

  [Fact]
  public void TwoPressesWithinIntervalCompleteGesture()
  {
    var gesture = new DoublePressGesture(Control, 0.5);

    Assert.False(gesture.OnKeyDown(Control, None, true, 0.0));
    gesture.OnKeyUp(Control);
    Assert.True(gesture.OnKeyDown(Control, None, true, 0.3));
  }

  [Fact]
  public void SlowSecondPressStartsNewGesture()
  {
    var gesture = new DoublePressGesture(Control, 0.5);

    Assert.False(gesture.OnKeyDown(Control, None, true, 0.0));
    gesture.OnKeyUp(Control);
    Assert.False(gesture.OnKeyDown(Control, None, true, 0.6));
    gesture.OnKeyUp(Control);
    Assert.True(gesture.OnKeyDown(Control, None, true, 0.9));
  }

  [Fact]
  public void RepeatsOfHeldKeyDoNotCount()
  {
    var gesture = new DoublePressGesture(Control, 0.5);

    Assert.False(gesture.OnKeyDown(Control, None, true, 0.0));
    Assert.False(gesture.OnKeyDown(Control, Control, true, 0.03));
    Assert.False(gesture.OnKeyDown(Control, Control, true, 0.06));
  }

  [Fact]
  public void PressThatDoesNotCountResetsGesture()
  {
    var gesture = new DoublePressGesture(Control, 0.5);

    Assert.False(gesture.OnKeyDown(Control, None, true, 0.0));
    gesture.OnKeyUp(Control);
    Assert.False(gesture.OnKeyDown(Control, None, false, 0.2));
    gesture.OnKeyUp(Control);
    Assert.False(gesture.OnKeyDown(Control, None, true, 0.4));
  }

  [Fact]
  public void ResetBetweenPressesCancelsGesture()
  {
    var gesture = new DoublePressGesture(Control, 0.5);

    Assert.False(gesture.OnKeyDown(Control, None, true, 0.0));
    gesture.OnKeyUp(Control);
    gesture.Reset();
    Assert.False(gesture.OnKeyDown(Control, None, true, 0.2));
  }

  [Fact]
  public void HeldKeyIsForgottenWhenFocusIsLost()
  {
    var gesture = new DoublePressGesture(Control, 0.5);

    Assert.False(gesture.OnKeyDown(Control, None, true, 0.0));
    gesture.OnFocusLost();
    Assert.False(gesture.OnKeyDown(Control, None, true, 1.0));
    gesture.OnKeyUp(Control);
    Assert.True(gesture.OnKeyDown(Control, None, true, 1.2));
  }

  [Fact]
  public void CompletedGestureNeedsTwoNewPresses()
  {
    var gesture = new DoublePressGesture(Control, 0.5);

    Assert.False(gesture.OnKeyDown(Control, None, true, 0.0));
    gesture.OnKeyUp(Control);
    Assert.True(gesture.OnKeyDown(Control, None, true, 0.2));
    gesture.OnKeyUp(Control);
    Assert.False(gesture.OnKeyDown(Control, None, true, 0.4));
    gesture.OnKeyUp(Control);
    Assert.True(gesture.OnKeyDown(Control, None, true, 0.6));
  }

  [Fact]
  public void KeyThatIsNotAModifierKeyResetsGesture()
  {
    var gesture = new DoublePressGesture(Control, 0.5);

    Assert.False(gesture.OnKeyDown(Control, None, true, 0.0));
    Assert.False(gesture.OnKeyDown(None, Control, true, 0.05));
    gesture.OnKeyUp(None);
    gesture.OnKeyUp(Control);
    Assert.False(gesture.OnKeyDown(Control, None, true, 0.2));
  }

  [Fact]
  public void KeyEventOfAnotherModifierKeyResetsGesture()
  {
    var gesture = new DoublePressGesture(Control, 0.5);

    Assert.False(gesture.OnKeyDown(Control, None, true, 0.0));
    gesture.OnKeyUp(Control);
    Assert.False(gesture.OnKeyDown(Shift, None, true, 0.1));
    gesture.OnKeyUp(Shift);
    Assert.False(gesture.OnKeyDown(Control, None, true, 0.2));
  }

  [Fact]
  public void KeyEventWithAnotherModifierKeyDownDoesNotCount()
  {
    var gesture = new DoublePressGesture(Control, 0.5);

    Assert.False(gesture.OnKeyDown(Control, Shift, true, 0.0));
    gesture.OnKeyUp(Control);
    Assert.False(gesture.OnKeyDown(Control, Shift, true, 0.2));
  }

  [Fact]
  public void TwoControlPressesFromModifierChangesCompleteGesture()
  {
    var gesture = new DoublePressGesture(Control, 0.5);

    Assert.False(gesture.OnModifierKeysChanged(Control, true, 0.0));
    Assert.False(gesture.OnModifierKeysChanged(None, true, 0.1));
    Assert.True(gesture.OnModifierKeysChanged(Control, true, 0.2));
  }

  [Fact]
  public void ShiftWhileControlIsDownResetsGesture()
  {
    var gesture = new DoublePressGesture(Control, 0.5);

    Assert.False(gesture.OnModifierKeysChanged(Control, true, 0.0));
    Assert.False(gesture.OnModifierKeysChanged(Control | Shift, true, 0.1));
    Assert.False(gesture.OnModifierKeysChanged(Shift, true, 0.15));
    Assert.False(gesture.OnModifierKeysChanged(None, true, 0.2));
    Assert.False(gesture.OnModifierKeysChanged(Control, true, 0.3));
  }

  [Fact]
  public void CommandBetweenControlPressesResetsGesture()
  {
    var gesture = new DoublePressGesture(Control, 0.5);

    Assert.False(gesture.OnModifierKeysChanged(Control, true, 0.0));
    Assert.False(gesture.OnModifierKeysChanged(None, true, 0.1));
    Assert.False(gesture.OnModifierKeysChanged(Command, true, 0.15));
    Assert.False(gesture.OnModifierKeysChanged(None, true, 0.2));
    Assert.False(gesture.OnModifierKeysChanged(Control, true, 0.3));
  }

  [Fact]
  public void ReleaseOfAnotherModifierKeyDoesNotResetGesture()
  {
    var gesture = new DoublePressGesture(Control, 0.5);

    Assert.False(gesture.OnModifierKeysChanged(Shift, true, 0.0));
    Assert.False(gesture.OnModifierKeysChanged(None, true, 0.1));
    Assert.False(gesture.OnModifierKeysChanged(Control, true, 0.2));
    Assert.False(gesture.OnModifierKeysChanged(None, true, 0.3));
    Assert.True(gesture.OnModifierKeysChanged(Control, true, 0.4));
  }

  [Fact]
  public void ControlWithAnotherModifierKeyDoesNotCount()
  {
    var gesture = new DoublePressGesture(Control, 0.5);

    Assert.False(gesture.OnModifierKeysChanged(Control | Shift, true, 0.0));
    Assert.False(gesture.OnModifierKeysChanged(None, true, 0.1));
    Assert.False(gesture.OnModifierKeysChanged(Control, true, 0.2));
  }

  [Fact]
  public void ControlPressThatCannotCountResetsGesture()
  {
    var gesture = new DoublePressGesture(Control, 0.5);

    Assert.False(gesture.OnModifierKeysChanged(Control, true, 0.0));
    Assert.False(gesture.OnModifierKeysChanged(None, true, 0.1));
    Assert.False(gesture.OnModifierKeysChanged(Control, false, 0.2));
    Assert.False(gesture.OnModifierKeysChanged(None, true, 0.3));
    Assert.False(gesture.OnModifierKeysChanged(Control, true, 0.4));
  }

  [Fact]
  public void FocusLossForgetsTheModifierKeysThatAreDown()
  {
    var gesture = new DoublePressGesture(Control, 0.5);

    Assert.False(gesture.OnModifierKeysChanged(Control, true, 0.0));
    gesture.OnFocusLost();
    Assert.False(gesture.OnModifierKeysChanged(Control, true, 1.0));
    Assert.False(gesture.OnModifierKeysChanged(None, true, 1.1));
    Assert.True(gesture.OnModifierKeysChanged(Control, true, 1.2));
  }

  [Fact]
  public void GestureOfAnotherKeyCountsThatKeyAndResetsOnControl()
  {
    var gesture = new DoublePressGesture(Shift, 0.5);

    Assert.False(gesture.OnModifierKeysChanged(Shift, true, 0.0));
    Assert.False(gesture.OnModifierKeysChanged(None, true, 0.1));
    Assert.False(gesture.OnModifierKeysChanged(Control, true, 0.15));
    Assert.False(gesture.OnModifierKeysChanged(None, true, 0.2));
    Assert.False(gesture.OnModifierKeysChanged(Shift, true, 0.3));
    Assert.False(gesture.OnModifierKeysChanged(None, true, 0.35));
    Assert.True(gesture.OnModifierKeysChanged(Shift, true, 0.4));
  }

  [Fact]
  public void PressThatComesAsKeyEventAndAsModifierChangeCountsOnce()
  {
    var gesture = new DoublePressGesture(Control, 0.5);

    Assert.False(gesture.OnKeyDown(Control, None, true, 0.0));
    Assert.False(gesture.OnModifierKeysChanged(Control, true, 0.0));
    gesture.OnKeyUp(Control);
    Assert.False(gesture.OnModifierKeysChanged(None, true, 0.1));
    Assert.True(gesture.OnModifierKeysChanged(Control, true, 0.2));
    Assert.False(gesture.OnKeyDown(Control, Control, true, 0.2));
  }
}