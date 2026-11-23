package com.jetbrains.rider.unity.test.cases.agents

import com.jetbrains.rider.plugins.unity.settings.agents.unityCliInstallDisclosure
import com.jetbrains.rider.plugins.unity.settings.agents.unityCliLocationText
import com.jetbrains.rider.plugins.unity.settings.agents.unityCliNewVersionMessage
import com.jetbrains.rider.plugins.unity.settings.agents.unityCliUpdateByHandMessage
import com.jetbrains.rider.plugins.unity.settings.agents.unityCliVersionMessage
import com.jetbrains.rider.test.annotations.Subsystem
import com.jetbrains.rider.test.annotations.report.ChecklistItems
import com.jetbrains.rider.test.annotations.report.Feature
import com.jetbrains.rider.test.reporting.SubsystemConstants
import com.jetbrains.rider.test.shared.constants.TeamCityTags
import org.junit.jupiter.api.Assertions.assertFalse
import org.junit.jupiter.api.Assertions.assertTrue
import org.junit.jupiter.api.Tag
import org.junit.jupiter.api.Test
import org.junit.jupiter.api.condition.DisabledOnOs
import org.junit.jupiter.api.condition.OS
import java.nio.file.Path

/**
 * What the Unity CLI section of the page says, and which values it escapes.
 *
 * Five sentences of the page carry a value Rider did not author: two versions, two paths and one
 * command. Each one reaches `comment`, which builds a `DslLabel`. That is a `JEditorPane` with an
 * HTML content type, and it inserts the string raw. So an unescaped `<` either breaks the line or
 * renders a live link, because the default hyperlink action of the component opens a browser.
 *
 * The page itself is out of reach: [com.jetbrains.rider.plugins.unity.settings.agents]
 * `.UnityForAgentsConfigurable` is internal, and the suite builds no user interface. These five
 * functions are the whole text of those rows, so they carry the rule instead.
 */
@Subsystem(SubsystemConstants.UNITY_PLUGIN)
@Feature("Unity for Agents")
@Tag(TeamCityTags.Plugins.Unity.General)
class UnityCliTextTest {
    @Test
    @ChecklistItems(["Unity for Agents/Versions in messages and notifications are escaped"])
    fun `the installed version is escaped`() {
        val message = unityCliVersionMessage(HOSTILE_VERSION)

        assertEscaped(message, "the installed version reached the markup unescaped")
    }

    @Test
    @ChecklistItems(["Unity for Agents/Versions in messages and notifications are escaped"])
    fun `an ordinary installed version passes through untouched`() {
        val message = unityCliVersionMessage("1.0.0-beta.11")

        assertTrue(message.contains("1.0.0-beta.11"), "escaping changed a real version: '$message'")
    }

    @Test
    @ChecklistItems(["Unity for Agents/Versions in messages and notifications are escaped"])
    fun `no local copy reads as a whole phrase and leaks no null`() {
        val message = unityCliVersionMessage(null)

        assertFalse(message.contains("null"), "the version row leaked a null: '$message'")
        assertTrue(message.contains("Not installed"), "the version row lost the empty state: '$message'")
    }

    @Test
    @ChecklistItems(["Unity for Agents/Versions in messages and notifications are escaped"])
    fun `the version on offer is escaped`() {
        // The channel manifest of the CDN reports this one, behind a blank check and nothing else.
        val message = unityCliNewVersionMessage(HOSTILE_VERSION)

        assertEscaped(message, "the version on offer reached the markup unescaped")
    }

    @Test
    @ChecklistItems(["Unity for Agents/Versions in messages and notifications are escaped"])
    fun `an ordinary version on offer passes through untouched`() {
        val message = unityCliNewVersionMessage("1.0.0-beta.11")

        assertTrue(message.contains("1.0.0-beta.11"), "escaping changed a real version: '$message'")
    }

    @Test
    @ChecklistItems(["Unity for Agents/Versions in messages and notifications are escaped"])
    fun `an update with no version named leaks no null`() {
        val message = unityCliNewVersionMessage(null)

        assertFalse(message.contains("null"), "the update row leaked a null: '$message'")
    }

    @Test
    @DisabledOnOs(OS.WINDOWS, disabledReason = WINDOWS_PATH_HAS_NO_MARKUP)
    @ChecklistItems(["Unity for Agents/Versions in messages and notifications are escaped"])
    fun `the location of the local copy is escaped`() {
        val text = unityCliLocationText(Path.of("/home/t/<b>games</b>/unity"))

        assertFalse(text.contains("<b>"), "the path reached the markup unescaped: '$text'")
        assertTrue(text.contains("&lt;b&gt;"), "the path was not escaped to '&lt;b&gt;': '$text'")
    }

    @Test
    @ChecklistItems(["Unity for Agents/Versions in messages and notifications are escaped"])
    fun `the disclosure states what the install does`() {
        val message = unityCliInstallDisclosure(foreignBinaryOnPath = null)

        // This sentence is the substance of the disclosure control, and the balloon carries the same.
        assertTrue(
            message.contains("installer script of Unity"),
            "the page lost the disclosure of the install: '$message'",
        )
    }

    @Test
    @DisabledOnOs(OS.WINDOWS, disabledReason = WINDOWS_PATH_HAS_NO_MARKUP)
    @ChecklistItems(["Unity for Agents/Versions in messages and notifications are escaped"])
    fun `the binary ahead on the PATH is named and escaped`() {
        val message = unityCliInstallDisclosure(Path.of("/usr/<i>local</i>/bin/unity"))

        assertFalse(message.contains("<i>"), "the PATH entry reached the markup unescaped: '$message'")
        assertTrue(message.contains("&lt;i&gt;"), "the PATH entry was not escaped at all: '$message'")
    }

    @Test
    @ChecklistItems(["Unity for Agents/Versions in messages and notifications are escaped"])
    fun `the command to run by hand is escaped`() {
        // The clipboard commands are fixed today, and this row must stay right if that changes.
        val message = unityCliUpdateByHandMessage("apt install <pkg>")

        assertFalse(message.contains("<pkg>"), "the command reached the markup unescaped: '$message'")
        assertTrue(message.contains("&lt;pkg&gt;"), "the command was not escaped at all: '$message'")
    }

    @Test
    @ChecklistItems(["Unity for Agents/Versions in messages and notifications are escaped"])
    fun `no safe command still reads as a whole sentence`() {
        val message = unityCliUpdateByHandMessage(null)

        assertFalse(message.contains("null"), "the manual update row leaked a null: '$message'")
        assertTrue(message.trim().endsWith("."), "the manual update row is not a sentence: '$message'")
    }

    private fun assertEscaped(message: String, what: String) {
        assertFalse(message.contains("<img"), "$what: '$message'")
        assertTrue(message.contains("&lt;img"), "$what, and it was not escaped at all: '$message'")
    }

    private companion object {
        const val HOSTILE_VERSION = "1.0.0<img src=x onerror=alert(1)>"

        /** `Path.of` refuses `<` and `>` on Windows, so no Windows path can carry markup. */
        const val WINDOWS_PATH_HAS_NO_MARKUP = "A Windows path cannot hold '<' or '>'"
    }
}
