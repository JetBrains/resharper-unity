using System;
using System.Linq;
using System.Reflection;
using JetBrains.Collections.Viewable;
using JetBrains.Diagnostics;
using JetBrains.Lifetimes;
using JetBrains.Rider.PathLocator;
using JetBrains.Rider.Unity.Editor.NonUnity;
using UnityEditor;
using UnityEditorInternal;
using UnityEngine;

namespace JetBrains.Rider.Unity.Editor.AgentPrompt
{
  /// <summary>
  /// Asks Rider to show the Air prompt overlay when the user presses Ctrl twice in the editor.
  /// </summary>
  /// <remarks>
  /// Unity has no public API for the key events of all editor windows. This class adds a handler to the internal
  /// <c>EditorApplication.globalEventHandler</c>, which the Unity shortcut manager also uses.
  /// </remarks>
  internal static class PromptGestureHandler
  {
    private const string NotConnectedMessage =
      "The project is not open in Rider\nOpen the project in Rider to use Ctrl+Ctrl for the Air prompt overlay.";

    private static readonly ILog ourLogger = Log.GetLog("PromptGestureHandler");
    private static readonly DoublePressGesture ourPressGesture = new(0.5);
    private static Type ourPlayModeViewType;

    public static void Initialize(Lifetime lifetime)
    {
      if (PluginSettings.SystemInfoRiderPlugin.OS != OS.Windows)
      {
        ourLogger.Verbose("The Ctrl+Ctrl prompt gesture is available only on Windows");
        return;
      }

      var globalEventHandlerField = typeof(EditorApplication).GetField("globalEventHandler",
        BindingFlags.Static | BindingFlags.NonPublic);
      if (globalEventHandlerField == null)
      {
        ourLogger.Warn(
          "EditorApplication.globalEventHandler is not found. The Ctrl+Ctrl prompt gesture is not available.");
        return;
      }

      var globalEventHandler = CreateGlobalEventHandler(globalEventHandlerField.FieldType);
      if (globalEventHandler == null)
      {
        ourLogger.Warn(
          "EditorApplication.globalEventHandler has an unknown type. The Ctrl+Ctrl prompt gesture is not available.");
        return;
      }

      // PlayModeView is the base class of the Game view since Unity 2019.3
      var editorAssembly = typeof(EditorWindow).Assembly;
      ourPlayModeViewType = editorAssembly.GetType("UnityEditor.PlayModeView") ??
                            editorAssembly.GetType("UnityEditor.GameView");

      lifetime.Bracket(
        () => globalEventHandlerField.SetValue(null,
          Delegate.Combine((Delegate)globalEventHandlerField.GetValue(null), globalEventHandler)),
        () => globalEventHandlerField.SetValue(null,
          Delegate.Remove((Delegate)globalEventHandlerField.GetValue(null), globalEventHandler)));
      lifetime.Bracket(() => Selection.selectionChanged += OnSelectionChanged,
        () => Selection.selectionChanged -= OnSelectionChanged);
      lifetime.Bracket(() => EditorApplication.update += OnUpdate,
        () => EditorApplication.update -= OnUpdate);
    }

    private static Delegate CreateGlobalEventHandler(Type fieldType)
    {
      // Unity 7 gives the event as an argument
      if (fieldType == typeof(Action<Event>)) return new Action<Event>(OnGlobalEvent);

      // Earlier versions set Event.current
      if (fieldType == typeof(EditorApplication.CallbackFunction))
        return new EditorApplication.CallbackFunction(() => OnGlobalEvent(Event.current));

      return null;
    }

    private static void OnGlobalEvent(Event current)
    {
      if (current == null)
        return;

      // rawType keeps the type of an event that another handler, e.g. the shortcut manager, has used
      switch (current.rawType)
      {
        case EventType.KeyDown:
          if (IsCtrl(current.keyCode))
          {
            if (ourPressGesture.OnKeyDown(IsBare(current) && !IsPlayModeViewFocused(),
                  EditorApplication.timeSinceStartup))
              RequestPromptOverlay();
          }
          else if (current.keyCode != KeyCode.None)
          {
            ourPressGesture.Reset();
          }

          break;
        case EventType.KeyUp:
          if (IsCtrl(current.keyCode))
            ourPressGesture.OnKeyUp();
          break;
        case EventType.MouseDown:
        case EventType.ScrollWheel:
          ourPressGesture.Reset();
          break;
      }
    }

    // A click that a window uses does not reach the global event handler. A Ctrl+click in the Hierarchy changes the selection.
    private static void OnSelectionChanged()
    {
      ourPressGesture.Reset();
    }

    private static void OnUpdate()
    {
      if (!InternalEditorUtility.isApplicationActive)
        ourPressGesture.OnFocusLost();
    }

    private static bool IsCtrl(KeyCode keyCode)
    {
      return keyCode == KeyCode.LeftControl || keyCode == KeyCode.RightControl;
    }

    private static bool IsBare(Event keyEvent)
    {
      return (keyEvent.modifiers & (EventModifiers.Shift | EventModifiers.Alt | EventModifiers.Command)) == 0;
    }

    // In play mode the game reads Ctrl, e.g. the default "Fire1" input is the left Ctrl key
    private static bool IsPlayModeViewFocused()
    {
      var focusedWindow = EditorWindow.focusedWindow;
      return EditorApplication.isPlaying && ourPlayModeViewType != null && focusedWindow != null
             && ourPlayModeViewType.IsInstanceOfType(focusedWindow);
    }

    private static void RequestPromptOverlay()
    {
      var model = UnityEditorProtocol.Models.FirstOrDefault();
      if (model == null)
      {
        ourLogger.Verbose("Ctrl+Ctrl: Rider is not connected, showing a notification");
        ShowNotConnectedNotification();
        return;
      }

      ourLogger.Verbose("Ctrl+Ctrl: requesting the prompt overlay");
      if (!model.RiderProcessId.HasValue())
      {
        ourLogger.Verbose("Rider process id is not received yet, skipping the prompt overlay request");
        return;
      }

      var opener = new RiderFileOpener(RiderPathProvider.RiderPathLocator.RiderLocatorEnvironment);
      opener.AllowSetForegroundWindow(model.RiderProcessId.Value);
      model.RequestPromptOverlay();
    }

    private static void ShowNotConnectedNotification()
    {
      var focusedWindow = EditorWindow.focusedWindow;
      if (focusedWindow != null)
        focusedWindow.ShowNotification(new GUIContent(NotConnectedMessage));
      else
        Debug.Log(NotConnectedMessage);
    }
  }
}