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
  /// The gesture works on each OS, see <see cref="DoublePressGesture"/>.
  /// </remarks>
  internal static class PromptGestureHandler
  {
    private const string NotConnectedMessage =
      "The project is not open in Rider\nOpen the project in Rider to use Ctrl+Ctrl for the Air prompt overlay.";

    private static readonly ILog ourLogger = Log.GetLog("PromptGestureHandler");
    private static readonly DoublePressGesture ourPressGesture = new(ModifierKeys.Control, 0.5);
    private static Type ourPlayModeViewType;

    public static void Initialize(Lifetime lifetime)
    {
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

      // macOS gives no key event for a modifier key alone
      if (PluginSettings.SystemInfoRiderPlugin.OS == OS.MacOSX)
      {
        lifetime.Bracket(() => EditorApplication.modifierKeysChanged += OnModifierKeysChanged,
          () => EditorApplication.modifierKeysChanged -= OnModifierKeysChanged);
      }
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
        // A character event has no key code
        case EventType.KeyDown when current.keyCode != KeyCode.None:
          if (ourPressGesture.OnKeyDown(ToModifierKey(current.keyCode), ToModifierKeys(current.modifiers),
                !IsPlayModeViewFocused(), EditorApplication.timeSinceStartup))
            RequestPromptOverlay();
          break;
        case EventType.KeyUp:
          ourPressGesture.OnKeyUp(ToModifierKey(current.keyCode));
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
      {
        ourPressGesture.OnFocusLost();
      }
    }

    private static void OnModifierKeysChanged()
    {
      // Only a press in the editor counts
      if (!InternalEditorUtility.isApplicationActive)
        return;

      // The callback gets no event, and Event.current can keep the keys of the last GUI event. A new event gets the
      // keys that are down now. The event is not sent.
      var modifiers = EditorGUIUtility.CommandEvent("ModifierKeysChanged").modifiers;
      if (ourPressGesture.OnModifierKeysChanged(ToModifierKeys(modifiers), !IsPlayModeViewFocused(),
            EditorApplication.timeSinceStartup))
        RequestPromptOverlay();
    }

    private static ModifierKeys ToModifierKey(KeyCode keyCode)
    {
      return keyCode switch
      {
        KeyCode.LeftShift or KeyCode.RightShift => ModifierKeys.Shift,
        KeyCode.LeftControl or KeyCode.RightControl => ModifierKeys.Control,
        KeyCode.LeftAlt or KeyCode.RightAlt => ModifierKeys.Alt,
        KeyCode.LeftCommand or KeyCode.RightCommand => ModifierKeys.Command,
        KeyCode.LeftWindows or KeyCode.RightWindows => ModifierKeys.Command,
        _ => ModifierKeys.None,
      };
    }

    private static ModifierKeys ToModifierKeys(EventModifiers modifiers)
    {
      var keys = ModifierKeys.None;
      if ((modifiers & EventModifiers.Shift) != 0) keys |= ModifierKeys.Shift;
      if ((modifiers & EventModifiers.Control) != 0) keys |= ModifierKeys.Control;
      if ((modifiers & EventModifiers.Alt) != 0) keys |= ModifierKeys.Alt;
      if ((modifiers & EventModifiers.Command) != 0) keys |= ModifierKeys.Command;
      return keys;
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
      // The backend sends the Rider process id only on Windows, where Rider needs it to take the foreground
      if (PluginSettings.SystemInfoRiderPlugin.OS == OS.Windows)
      {
        if (!model.RiderProcessId.HasValue())
        {
          ourLogger.Verbose("Rider process id is not received yet, skipping the prompt overlay request");
          return;
        }

        var opener = new RiderFileOpener(RiderPathProvider.RiderPathLocator.RiderLocatorEnvironment);
        opener.AllowSetForegroundWindow(model.RiderProcessId.Value);
      }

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