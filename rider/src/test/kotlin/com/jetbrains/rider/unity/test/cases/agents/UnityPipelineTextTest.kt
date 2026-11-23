package com.jetbrains.rider.unity.test.cases.agents

import com.jetbrains.rider.plugins.unity.settings.agents.UnityMcpSectionState
import com.jetbrains.rider.plugins.unity.settings.agents.UnityPipelineFailure
import com.jetbrains.rider.plugins.unity.settings.agents.UnityPipelineOperation
import com.jetbrains.rider.plugins.unity.settings.agents.unityPipelineBusyMessage
import com.jetbrains.rider.plugins.unity.settings.agents.unityPipelineFailureMessage
import com.jetbrains.rider.plugins.unity.settings.agents.unityPipelineGateMessage
import com.jetbrains.rider.plugins.unity.settings.agents.unityPipelineInstallHint
import com.jetbrains.rider.plugins.unity.settings.agents.unityPipelineNewVersionMessage
import com.jetbrains.rider.plugins.unity.settings.agents.unityPipelineOldEditorMessage
import com.jetbrains.rider.plugins.unity.settings.agents.unityPipelineVersionMessage
import com.jetbrains.rider.test.annotations.Subsystem
import com.jetbrains.rider.test.annotations.report.ChecklistItems
import com.jetbrains.rider.test.annotations.report.Feature
import com.jetbrains.rider.test.reporting.SubsystemConstants
import com.jetbrains.rider.test.shared.constants.TeamCityTags
import org.junit.jupiter.api.Assertions.assertFalse
import org.junit.jupiter.api.Assertions.assertNotNull
import org.junit.jupiter.api.Assertions.assertNull
import org.junit.jupiter.api.Assertions.assertTrue
import org.junit.jupiter.api.Tag
import org.junit.jupiter.api.Test

/**
 * Pins the texts of the Unity Pipeline Package section.
 */
@Subsystem(SubsystemConstants.UNITY_PLUGIN)
@Feature("Unity for Agents")
@Tag(TeamCityTags.Plugins.Unity.General)
class UnityPipelineTextTest {
    @Test
    @ChecklistItems(["Unity for Agents/Versions in messages and notifications are escaped"])
    fun `the install hint escapes a hostile version and passes an ordinary version through untouched`() {
        val hostileMessage = unityPipelineInstallHint(HOSTILE_VERSION)
        assertEscaped(hostileMessage, "the install hint reached the markup unescaped")

        val ordinaryVersion = "0.8.0-exp.1"
        val ordinaryMessage = unityPipelineInstallHint(ordinaryVersion)
        assertTrue(ordinaryMessage.contains(ordinaryVersion), "escaping changed '$ordinaryVersion': '$ordinaryMessage'")
    }

    @Test
    @ChecklistItems(["Unity for Agents/Versions in messages and notifications are escaped"])
    fun `the install hint with no version contains no null and no placeholder`() {
        val message = unityPipelineInstallHint(null)
        assertFalse(message.contains("null"), "the install hint leaked a null: '$message'")
        assertFalse(message.contains("{0}"), "the install hint leaked a placeholder: '$message'")
    }

    @Test
    @ChecklistItems(["Unity for Agents/Versions in messages and notifications are escaped"])
    fun `the version message and the new-version message escape a hostile version`() {
        val versionMessage = unityPipelineVersionMessage(HOSTILE_VERSION)
        assertEscaped(versionMessage, "the version message reached the markup unescaped")

        val newVersionMessage = unityPipelineNewVersionMessage(HOSTILE_VERSION)
        assertEscaped(newVersionMessage, "the new-version message reached the markup unescaped")
    }

    @Test
    @ChecklistItems(["Unity for Agents/Versions in messages and notifications are escaped"])
    fun `the gate message is not null for closed states and is null for checking and ready`() {
        assertNotNull(unityPipelineGateMessage(UnityMcpSectionState.NO_PROJECT))
        assertNotNull(unityPipelineGateMessage(UnityMcpSectionState.NOT_TRUSTED))
        assertNotNull(unityPipelineGateMessage(UnityMcpSectionState.NO_CLI))
        assertNull(unityPipelineGateMessage(UnityMcpSectionState.CHECKING))
        assertNull(unityPipelineGateMessage(UnityMcpSectionState.READY))
    }

    @Test
    @ChecklistItems(["Unity for Agents/Versions in messages and notifications are escaped"])
    fun `every failure value has a non-blank message without placeholders`() {
        for (failure in UnityPipelineFailure.entries) {
            val message = unityPipelineFailureMessage(failure)
            assertTrue(message.isNotBlank(), "message for $failure was blank")
            assertFalse(message.contains("{0}"), "message for $failure leaked placeholder: '$message'")
        }
    }

    @Test
    @ChecklistItems(["Unity for Agents/Versions in messages and notifications are escaped"])
    fun `every failure value has a sentence that ends with a full stop`() {
        for (failure in UnityPipelineFailure.entries) {
            val message = unityPipelineFailureMessage(failure)
            assertTrue(message.isNotBlank() && message.endsWith("."), "message for $failure is no sentence with a full stop: '$message'")
        }
    }

    @Test
    @ChecklistItems(["Unity for Agents/Versions in messages and notifications are escaped"])
    fun `every unity pipeline operation value has a non-blank busy message`() {
        for (operation in UnityPipelineOperation.entries) {
            val message = unityPipelineBusyMessage(operation)
            assertTrue(message.isNotBlank(), "busy message for $operation was blank")
        }
    }

    @Test
    @ChecklistItems(["Unity for Agents/Versions in messages and notifications are escaped"])
    fun `the old Editor failure is a sentence that ends with a full stop`() {
        val message = unityPipelineFailureMessage(UnityPipelineFailure.EDITOR_TOO_OLD)
        assertTrue(message.isNotBlank() && message.endsWith("."), "the old Editor failure is no sentence: '$message'")
    }

    @Test
    @ChecklistItems(["Unity for Agents/Versions in messages and notifications are escaped"])
    fun `the old Editor message names both versions`() {
        val message = unityPipelineOldEditorMessage("6000.0", "2022.3.62f1")
        assertTrue(message.contains("6000.0"), "the old Editor message lacks the minimum version: '$message'")
        assertTrue(message.contains("2022.3.62f1"), "the old Editor message lacks the project version: '$message'")
    }

    @Test
    @ChecklistItems(["Unity for Agents/Versions in messages and notifications are escaped"])
    fun `the old Editor message escapes a hostile version`() {
        assertEscaped(unityPipelineOldEditorMessage(HOSTILE_VERSION, "2022.3.62f1"), "the minimum version reached the markup unescaped")
        assertEscaped(unityPipelineOldEditorMessage("6000.0", HOSTILE_VERSION), "the project version reached the markup unescaped")
    }

    private fun assertEscaped(message: String, what: String) {
        assertFalse(message.contains("<img"), "$what: '$message'")
        assertTrue(message.contains("&lt;img"), "$what, and it was not escaped to '&lt;img': '$message'")
    }

    private companion object {
        const val HOSTILE_VERSION = "1.0.0<img src=x onerror=alert(1)>"
    }
}
