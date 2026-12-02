package com.jetbrains.rider.unity.test.framework.base

import com.jetbrains.rd.platform.diagnostics.LogTraceScenario
import com.jetbrains.rider.diagnostics.LogTraceScenarios
import com.jetbrains.rider.test.enums.EngineVersion
import com.jetbrains.rider.test.enums.TuanjieVersion
import com.jetbrains.rider.test.enums.UnityBackend
import com.jetbrains.rider.test.facades.solution.RiderExistingSolutionApiFacade
import com.jetbrains.rider.test.facades.solution.SolutionApiFacade
import com.jetbrains.rider.test.framework.frameworkLogger
import com.jetbrains.rider.test.framework.testData.InheritanceBasedTestDataStorage
import com.jetbrains.rider.test.framework.testData.TestDataStorage
import com.jetbrains.rider.test.scriptingApi.absoluteCanonicalPath
import com.jetbrains.rider.test.scriptingApi.getEngineExecutableInstallationPath
import com.jetbrains.rider.test.scriptingApi.putUnityProjectToTempTestDir
import com.jetbrains.rider.test.scriptingApi.getRiderPackageVersion
import com.jetbrains.rider.test.scriptingApi.setRiderPackageVersion
import com.jetbrains.rider.test.scriptingApi.waitForSlnGeneratedByUnity
import com.jetbrains.rider.test.scriptingApi.withPreparedUnityProjectCache
import com.jetbrains.rider.unity.test.framework.api.getUnityDependentGoldFile
import com.jetbrains.rider.unity.test.framework.api.startUnity
import org.junit.jupiter.api.BeforeEach
import java.nio.file.Files
import java.nio.file.Path
import java.nio.file.StandardCopyOption
import java.time.Duration
import kotlin.io.path.exists
import kotlin.io.path.pathString

abstract class IntegrationTestWithUnityProjectBase : IntegrationTestWithGeneratedSolutionBase() {
    private lateinit var unityProjectPath: Path

  protected val engineVersion: EngineVersion
    get() {
      val settings = getUnityTestSettingsAnnotation()
      return settings.tuanjieVersion.takeIf { it != TuanjieVersion.NONE } ?: settings.unityVersion
    }

    protected val unityBackend: UnityBackend
        get() = getUnityTestSettingsAnnotation().unityBackend

    override val traceScenarios: Set<LogTraceScenario>
        get() = super.traceScenarios + LogTraceScenarios.Debugger
    
    private val unityExecutable: Path by lazy { getEngineExecutableInstallationPath(engineVersion) }

    override val customGoldSuffixes: List<String>
        get() = listOf("_${engineVersion.version.lowercase()}")

    override val testGoldFile: Path
        get() = getUnityDependentGoldFile(engineVersion, super.testGoldFile).takeIf { it.exists() }
                ?: getUnityDependentGoldFile(
                    engineVersion,
                    Path.of(super.testGoldFile.pathString.replace(this::class.simpleName.toString(), ""))
                )
    override val testDataStorage: TestDataStorage by lazy { InheritanceBasedTestDataStorage(testProcessor) }


    override val solutionApiFacade: SolutionApiFacade by lazy { RiderExistingSolutionApiFacade() }

    // Generates the sln/csproj with Unity before the solution is opened, then delegates to the
    // generated-solution orchestration (open → model settings → start Unity → run configs → build).
    @BeforeEach
    override fun setUpTestCaseSolution() {
        unityProjectPath = putUnityProjectToTempTestDir(testMethod.solution!!.name, testWorkDirectory, solutionSourceRootDirectory, testDataDirectory)
        val riderPackageVersion = getRiderPackageVersion(engineVersion)
        withPreparedUnityProjectCache(unityProjectPath, unityExecutable, riderPackageVersion) {
            useManifestForEngineVersion(unityProjectPath)
            setRiderPackageVersion(unityProjectPath, riderPackageVersion)

            val attemptsCount = 3
            for (i in 1..attemptsCount) {
                val unityProcessHandle = startUnity(
                    executable = unityExecutable.absoluteCanonicalPath,
                    projectPath = unityProjectPath.absoluteCanonicalPath,
                    withCoverage = false,
                    resetEditorPrefs = resetEditorPrefs,
                    useRiderTestPath = useRiderTestPath,
                    batchMode = batchMode,
                    generateSolution = true
                )

                //Generate sln and csproj
                frameworkLogger.info(
                    "Unity Editor has been started, waiting for sln/csproj structure to be generated, attempt:$i/$attemptsCount")
                val isSolutionGenerated = waitForSlnGeneratedByUnity(unityProcessHandle, unityProjectPath.absoluteCanonicalPath,
                                                                     Duration.ofMinutes(2L * i))
                if (isSolutionGenerated) {
                    frameworkLogger.info("Sln/csproj structure has been created, opening project in Rider")
                    return@withPreparedUnityProjectCache true
                }
                frameworkLogger.info("Sln/csproj structure hasn't been created")
            }
            false
        }
        super.setUpTestCaseSolution()
    }

    private fun useManifestForEngineVersion(projectPath: Path) {
        val versionManifest = projectPath.resolve("manifest.${engineVersion.version}.json")
        if (!versionManifest.exists()) return
        Files.move(versionManifest, projectPath.resolve("Packages/manifest.json"), StandardCopyOption.REPLACE_EXISTING)
    }
}