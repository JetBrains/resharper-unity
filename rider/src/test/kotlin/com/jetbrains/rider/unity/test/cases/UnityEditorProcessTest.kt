package com.jetbrains.rider.unity.test.cases

import com.intellij.execution.process.ProcessInfo
import com.jetbrains.rider.plugins.unity.run.UnityRunUtil
import com.jetbrains.rider.test.annotations.Subsystem
import com.jetbrains.rider.test.annotations.report.Feature
import com.jetbrains.rider.test.annotations.report.Issue
import com.jetbrains.rider.test.reporting.SubsystemConstants
import com.jetbrains.rider.test.shared.constants.TeamCityTags
import org.junit.jupiter.api.Assertions.assertFalse
import org.junit.jupiter.api.Assertions.assertTrue
import org.junit.jupiter.api.BeforeEach
import org.junit.jupiter.api.Tag
import org.junit.jupiter.api.Test
import org.junit.jupiter.api.io.TempDir
import java.nio.file.Path

/**
 * Which local processes [UnityRunUtil.isUnityEditorProcess] accepts as a Unity editor.
 *
 * The executable of the Unity CLI also has an editor name. The check that rejects the CLI is a heuristic. It can miss the CLI,
 * but it must not reject an editor. So most cases are editors that meet some of the conditions of the CLI.
 *
 * The paths are in a real temporary folder, because [ProcessInfo] makes each path canonical. The process list of Windows gives
 * no executable path, so the Windows cases give only the executable name.
 */
@Subsystem(SubsystemConstants.UNITY_DEBUG)
@Feature("Debug Unity Editor")
@Issue("RIDER-144630")
@Tag(TeamCityTags.Plugins.Unity.General)
class UnityEditorProcessTest {
    @TempDir
    lateinit var temporaryDirectory: Path

    private lateinit var root: Path

    @BeforeEach
    fun resolveRoot() {
        root = temporaryDirectory.toRealPath()
    }

    @Test
    fun `the Unity CLI of Unity Hub on macOS is not an editor`() {
        val process = process(path("Applications", "Unity Hub.app", "Contents", "Resources", "unity"), "serve")

        assertFalse(UnityRunUtil.isUnityEditorProcess(process))
    }

    @Test
    fun `the Unity CLI of Unity Hub on Windows is not an editor`() {
        val process = windowsProcess("unity.exe", "serve")

        assertFalse(UnityRunUtil.isUnityEditorProcess(process))
    }

    @Test
    fun `the Unity CLI with an executable path on Windows is not an editor`() {
        val process = process(path("Unity Hub", "resources", "unity.exe"), "serve")

        assertFalse(UnityRunUtil.isUnityEditorProcess(process))
    }

    @Test
    fun `the Unity CLI that an agent runs is not an editor`() {
        val process = process(path("home", "user", ".unity", "bin", "unity"), "mcp")

        assertFalse(UnityRunUtil.isUnityEditorProcess(process))
    }

    @Test
    fun `the Unity CLI that an agent runs on Windows is not an editor`() {
        val process = windowsProcess("unity.exe", "mcp")

        assertFalse(UnityRunUtil.isUnityEditorProcess(process))
    }

    @Test
    fun `a link with another name to the Unity CLI is not an editor`() {
        val process = process(path("home", "user", ".unity", "bin", "unity"), "mcp", executableName = "Unity")

        assertFalse(UnityRunUtil.isUnityEditorProcess(process))
    }

    @Test
    fun `the Unity editor on macOS is an editor`() {
        val executable = path("Applications", "Unity", "Hub", "Editor", "6000.3.0f1", "Unity.app", "Contents", "MacOS", "Unity")
        val process = process(executable, "-projectPath /Users/user/Game")

        assertTrue(UnityRunUtil.isUnityEditorProcess(process))
    }

    @Test
    fun `the Unity editor on Windows is an editor`() {
        val process = windowsProcess("Unity.exe", "-projectPath C:\\Projects\\Game")

        assertTrue(UnityRunUtil.isUnityEditorProcess(process))
    }

    @Test
    fun `an editor that starts through a lowercase path is an editor`() {
        // The file system of macOS ignores the case, and the process list gives the name as the process started.
        val executable = path("Applications", "Unity", "Hub", "Editor", "6000.3.0f1", "Unity.app", "Contents", "MacOS", "unity")
        val process = process(executable, "-projectPath /Users/user/Game")

        assertTrue(UnityRunUtil.isUnityEditorProcess(process))
    }

    @Test
    fun `an editor with a lowercase name and no arguments is an editor`() {
        val executable = path("Applications", "Unity", "Hub", "Editor", "6000.3.0f1", "Unity.app", "Contents", "MacOS", "unity")
        val process = process(executable, "")

        assertTrue(UnityRunUtil.isUnityEditorProcess(process))
    }

    @Test
    fun `a process with the name Unity and a CLI command is an editor`() {
        val process = windowsProcess("Unity.exe", "serve")

        assertTrue(UnityRunUtil.isUnityEditorProcess(process))
    }

    @Test
    fun `a link with the name unity to the editor is an editor also with a CLI command`() {
        // The process list gives the name of the link and the canonical path of the editor.
        val executable = path("Unity", "Hub", "Editor", "6000.3.0f1", "Editor", "Unity")
        val process = process(executable, "serve", executableName = "unity")

        assertTrue(UnityRunUtil.isUnityEditorProcess(process))
    }

    @Test
    fun `a CLI command with a project argument is an editor`() {
        val process = process(path("home", "user", ".unity", "bin", "unity"), "mcp -projectPath /home/user/Game")

        assertTrue(UnityRunUtil.isUnityEditorProcess(process))
    }

    @Test
    fun `the Unity debug process on Linux is an editor`() {
        val process = process(path("Unity", "Hub", "Editor", "6000.3.0f1", "Editor", "Unity_s.debug"), "-projectPath /home/user/Game")

        assertTrue(UnityRunUtil.isUnityEditorProcess(process))
    }

    @Test
    fun `the Tuanjie editor is an editor`() {
        val process = windowsProcess("Tuanjie.exe", "-projectPath C:\\Projects\\Game")

        assertTrue(UnityRunUtil.isUnityEditorProcess(process))
    }

    private fun path(vararg names: String): Path = Path.of(root.toString(), *names)

    private fun process(executable: Path, args: String, executableName: String = executable.fileName.toString()): ProcessInfo =
        ProcessInfo(PID, "$executable $args", executableName, args, executable.toString())

    /** The process list of Windows gives the executable name with its case on the disk, and no executable path. */
    private fun windowsProcess(executableName: String, args: String): ProcessInfo =
        ProcessInfo(PID, "$executableName $args", executableName, args)

    private companion object {
        const val PID = 4242
    }
}
