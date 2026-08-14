package com.jetbrains.rider.plugins.unity.settings

import com.jetbrains.rider.plugins.unity.UnityBundle
import com.jetbrains.rider.settings.simple.SimpleOptionsPage

/**
 * Surfaces the backend's ConditionalImportsPage. A backend option page is not shown by Rider on its own, it needs a
 * configurable declared here and registered in intellij.rider.plugins.unity.backend.xml.
 */
class ConditionalImportsOptionPage : SimpleOptionsPage(
  UnityBundle.message("configurable.name.conditional.imports"),
  "ConditionalImportsPage") {
  override fun getId() = "preferences.build.unityPlugin.conditionalImports"
}
