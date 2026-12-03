using JetBrains.Rider.Unity.Editor.NonUnity;
using Xunit;

namespace JetBrains.Rider.Unity.Editor.Tests;

public class DoublePressGestureTest
{
  [Fact]
  public void TwoPressesWithinIntervalCompleteGesture()
  {
    var gesture = new DoublePressGesture(0.5);

    Assert.False(gesture.OnKeyDown(true, 0.0));
    gesture.OnKeyUp();
    Assert.True(gesture.OnKeyDown(true, 0.3));
  }

  [Fact]
  public void SlowSecondPressStartsNewGesture()
  {
    var gesture = new DoublePressGesture(0.5);

    Assert.False(gesture.OnKeyDown(true, 0.0));
    gesture.OnKeyUp();
    Assert.False(gesture.OnKeyDown(true, 0.6));
    gesture.OnKeyUp();
    Assert.True(gesture.OnKeyDown(true, 0.9));
  }

  [Fact]
  public void RepeatsOfHeldKeyDoNotCount()
  {
    var gesture = new DoublePressGesture(0.5);

    Assert.False(gesture.OnKeyDown(true, 0.0));
    Assert.False(gesture.OnKeyDown(true, 0.03));
    Assert.False(gesture.OnKeyDown(true, 0.06));
  }

  [Fact]
  public void PressThatDoesNotCountResetsGesture()
  {
    var gesture = new DoublePressGesture(0.5);

    Assert.False(gesture.OnKeyDown(true, 0.0));
    gesture.OnKeyUp();
    Assert.False(gesture.OnKeyDown(false, 0.2));
    gesture.OnKeyUp();
    Assert.False(gesture.OnKeyDown(true, 0.4));
  }

  [Fact]
  public void ResetBetweenPressesCancelsGesture()
  {
    var gesture = new DoublePressGesture(0.5);

    Assert.False(gesture.OnKeyDown(true, 0.0));
    gesture.OnKeyUp();
    gesture.Reset();
    Assert.False(gesture.OnKeyDown(true, 0.2));
  }

  [Fact]
  public void HeldKeyIsForgottenWhenFocusIsLost()
  {
    var gesture = new DoublePressGesture(0.5);

    Assert.False(gesture.OnKeyDown(true, 0.0));
    gesture.OnFocusLost();
    Assert.False(gesture.OnKeyDown(true, 1.0));
    gesture.OnKeyUp();
    Assert.True(gesture.OnKeyDown(true, 1.2));
  }

  [Fact]
  public void CompletedGestureNeedsTwoNewPresses()
  {
    var gesture = new DoublePressGesture(0.5);

    Assert.False(gesture.OnKeyDown(true, 0.0));
    gesture.OnKeyUp();
    Assert.True(gesture.OnKeyDown(true, 0.2));
    gesture.OnKeyUp();
    Assert.False(gesture.OnKeyDown(true, 0.4));
    gesture.OnKeyUp();
    Assert.True(gesture.OnKeyDown(true, 0.6));
  }
}