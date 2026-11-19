package com.jetbrains.rider.unity.test.cases.integrationTests

import com.intellij.openapi.util.io.toCanonicalPath
import com.intellij.util.system.OS
import com.jetbrains.rd.platform.diagnostics.LogTraceScenario
import com.jetbrains.rd.util.lifetime.Lifetime
import com.jetbrains.rd.util.lifetime.LifetimeDefinition
import com.jetbrains.rd.util.lifetime.isAlive
import com.jetbrains.rider.diagnostics.LogTraceScenarios
import com.jetbrains.rider.plugins.unity.run.UnityDebugTarget
import com.jetbrains.rider.plugins.unity.run.UnityPlayerListener
import com.jetbrains.rider.test.OpenSolutionParams
import com.jetbrains.rider.test.asserts.shouldBeTrue
import com.jetbrains.rider.test.enums.EngineVersion
import com.jetbrains.rider.test.enums.TuanjieVersion
import com.jetbrains.rider.test.enums.UnityBackend
import com.jetbrains.rider.test.facades.solution.RiderExistingSolutionApiFacade
import com.jetbrains.rider.test.facades.solution.SolutionApiFacade
import com.jetbrains.rider.test.framework.frameworkLogger
import com.jetbrains.rider.test.scriptingApi.absoluteCanonicalPath
import com.jetbrains.rider.test.scriptingApi.allowUnityPathVfsRootAccess
import com.jetbrains.rider.test.scriptingApi.combine
import com.jetbrains.rider.test.scriptingApi.copyRecursivelyTo
import com.jetbrains.rider.test.scriptingApi.createLibraryFolderIfNotExist
import com.jetbrains.rider.test.scriptingApi.getEngineExecutableInstallationPath
import com.jetbrains.rider.test.scriptingApi.getRiderPackageVersion
import com.jetbrains.rider.test.scriptingApi.setExecutablePermissions
import com.jetbrains.rider.test.scriptingApi.setRiderPackageVersion
import com.jetbrains.rider.unity.test.framework.FirewallHelper.addAllowRuleToFirewall
import com.jetbrains.rider.unity.test.framework.FirewallHelper.removeRuleFromFirewall
import com.jetbrains.rider.unity.test.framework.api.activateRiderFrontendTest
import com.jetbrains.rider.unity.test.framework.api.getUnityDependentGoldFile
import com.jetbrains.rider.unity.test.framework.api.prepareAssemblies
import com.jetbrains.rider.unity.test.framework.base.BaseTestWithUnitySetup
import kotlinx.coroutines.CompletableDeferred
import org.junit.jupiter.api.AfterEach
import org.junit.jupiter.api.BeforeEach
import java.nio.file.Path
import java.util.concurrent.TimeUnit
import kotlin.io.path.absolutePathString
import kotlin.io.path.exists
import kotlin.io.path.isDirectory
import kotlin.io.path.name
import kotlin.io.path.pathString
import kotlin.test.assertNotNull

abstract class UnityPlayerTestBase : BaseTestWithUnitySetup() {
    override fun modifyOpenSolutionParams(params: OpenSolutionParams) {
        super.modifyOpenSolutionParams(params)
        params.waitForCaches = true
        params.preprocessTempDirectory = {
            lifetimeDefinition = LifetimeDefinition()
            allowUnityPathVfsRootAccess(lifetimeDefinition)
            createLibraryFolderIfNotExist(it)
        }
    }

    override val solutionApiFacade: SolutionApiFacade by lazy { RiderExistingSolutionApiFacade() }

    protected val engineVersion: EngineVersion
        get() {
            val settings = getUnityTestSettingsAnnotation()
            return settings.tuanjieVersion.takeIf { it != TuanjieVersion.NONE } ?: settings.unityVersion
        }

    protected val unityBackend: UnityBackend
        get() = getUnityTestSettingsAnnotation().unityBackend


    private val unityExecutable: Path by lazy { getEngineExecutableInstallationPath(engineVersion) }
    private lateinit var unityProjectPath: Path
    private lateinit var lifetimeDefinition: LifetimeDefinition
    private lateinit var unityPlayerFile: Path

    /** Ends after each test. */
    protected val testLifetime: Lifetime
        get() = lifetimeDefinition.lifetime

    override val traceScenarios: Set<LogTraceScenario>
        get() = super.traceScenarios + LogTraceScenarios.Debugger
    override val testClassDataDirectory: Path
        get() = super.testClassDataDirectory.parent.combine(DotsDebuggerTest::class.simpleName!!)
    override val testCaseSourceDirectory: Path
        get() = testClassDataDirectory.combine(super.testProcessor.testMethod.name).combine("source")

    private fun buildUnityPlayer(unityBackend: UnityBackend) {
        val buildLogFile = testMethod.logDirectory.combine("PlayerBuild.log")
        val buildTarget = when (OS.CURRENT) {
            OS.macOS -> "OSXUniversal"
            OS.Windows -> "Win64"
            OS.Linux -> "Linux64"
            else -> error("Unsupported OS for Unity player build: ${OS.CURRENT}")
        }

        val process = ProcessBuilder(
            unityExecutable.absolutePathString(),
            "-batchmode", "-quit",
            "-projectPath", unityProjectPath.absolutePathString(),
            "-executeMethod", "BuildScript.Build",
            "-logFile", buildLogFile.toCanonicalPath(),
            "-buildTarget", buildTarget,
            "-backend", unityBackend.toString()
        ).start()
        try {
            process.waitFor(5, TimeUnit.MINUTES)
            assert(process.exitValue() == 0) { "Unity Build failed! Check logs at: ${buildLogFile.toRealPath().pathString}" }
            // On macOS need to explicitly allow listening to the incoming connections
            if (OS.CURRENT == OS.macOS) {
                unityPlayerFile = getPlayerFile()
                addAllowRuleToFirewall(unityPlayerFile.absoluteCanonicalPath)
            }
        } finally {
          process.destroyForcibly()
        }
    }

    protected fun getPlayerFile(): Path {
        val buildDir = unityProjectPath.resolve("Builds")
        val executableName =  unityProjectPath.name
        val gameFilePath = when (OS.CURRENT) {
            OS.macOS -> "$executableName.app"
            OS.Windows -> "$executableName.exe"
            OS.Linux -> executableName
            else -> error("Unsupported OS for Unity player build: ${OS.CURRENT}")
        }
        val gameFullPath = if (OS.CURRENT == OS.macOS) {
            buildDir
                .resolve(gameFilePath)
                .resolve("Contents/MacOS")
                .resolve(executableName)
        } else {
            buildDir.resolve(gameFilePath)
        }
        require(gameFullPath.exists()) {
            "Built Unity player not found at expected path: ${gameFullPath.absolutePathString()}"
        }
        return gameFullPath
    }

    override val testGoldFile: Path
        get() {
            return getUnityDependentGoldFile(engineVersion, super.testGoldFile, unityBackend.toString()).takeIf { it.exists() }
                   ?: getUnityDependentGoldFile(
                       engineVersion,
                       Path.of(super.testGoldFile.pathString.replace(this::class.simpleName.toString(), "")),
                       unityBackend.toString().lowercase()
                   )
        }

    private fun putUnityProjectToTempTestDir(
        solutionDirectoryName: String,
    ): Path {
        val solutionName: String = Path.of(solutionDirectoryName).name
        val workDirectory = testWorkDirectory.resolve(solutionName)
        val sourceDirectory = solutionSourceRootDirectory.resolve(solutionDirectoryName)
        // Copy solution from sources
        sourceDirectory.copyRecursivelyTo(workDirectory)
        workDirectory.isDirectory().shouldBeTrue("Expected '${workDirectory.absolutePathString()}' to be a directory")

        return workDirectory
    }

    @BeforeEach
    override fun setUpTestCaseSolution() {
        unityProjectPath = putUnityProjectToTempTestDir(testMethod.solution!!.name)
        setRiderPackageVersion(unityProjectPath, getRiderPackageVersion(engineVersion))
        super.setUpTestCaseSolution()
        prepareAssemblies(project, activeSolutionDirectory)
        buildUnityPlayer(unityBackend)
        setUpModelSettings()
    }

    open fun setUpModelSettings() {
        activateRiderFrontendTest()
    }

    @AfterEach
    fun terminateLifetimeDefinition() {
        if (::lifetimeDefinition.isInitialized && lifetimeDefinition.isAlive) {
            lifetimeDefinition.terminate()
        }
    }

    @AfterEach
    fun cleanupFirewallRules() {
        if (OS.CURRENT == OS.macOS && ::unityPlayerFile.isInitialized) {
            removeRuleFromFirewall(unityPlayerFile.absoluteCanonicalPath)
        }
    }

    suspend fun discoverDebuggableUnityProcess(lifetime: Lifetime, filter: (UnityDebugTarget) -> Boolean): UnityDebugTarget {
        val result = CompletableDeferred<UnityDebugTarget>()
        lifetime.onTermination { result.cancel() }

        frameworkLogger.info("Starting UnityPlayerListener")
        try {

            UnityPlayerListener()
                .startListening(lifetime,
                                {
                                    frameworkLogger.info("#### Found non-matching Unity Player process:$it")
                                    if (filter(it) && !result.isCompleted) {
                                        frameworkLogger.info("Found Unity Player process:$it")
                                        result.complete(it)
                                    }
                                },
                                {})
        }
        catch (exception: Throwable) {
            frameworkLogger.error("Failed to find Unity Player process", exception)
            result.completeExceptionally(exception)
        }

        return result.await()
    }

    fun startGameExecutable(playerFile: Path, logPath: Path): Process? {
        assertNotNull(playerFile, "Game executable not found after build!")

        return try {
            frameworkLogger.info("Starting game process: $playerFile")
            playerFile.setExecutablePermissions()
            val process = ProcessBuilder(mutableListOf(playerFile.pathString, "-logfile", logPath.toString(), "-batchMode")).start()
            frameworkLogger.info("Game process started: ${process.info()}")
            process
        } catch (exception: Throwable) {
            frameworkLogger.error("Failed to start game process $playerFile", exception)
            null
        }
    }
}
