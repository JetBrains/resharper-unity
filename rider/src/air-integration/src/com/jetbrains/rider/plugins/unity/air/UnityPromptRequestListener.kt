package com.jetbrains.rider.plugins.unity.air

import com.intellij.air.frontend.prompt.api.AgentPromptDefaultContextPolicy
import com.intellij.air.frontend.prompt.api.AgentPromptInvocationData
import com.intellij.air.frontend.prompt.api.AgentPromptOverlayService
import com.intellij.openapi.client.ClientProjectSession
import com.intellij.openapi.components.serviceOrNull
import com.intellij.openapi.diagnostic.logger
import com.intellij.openapi.project.Project
import com.jetbrains.rd.protocol.SolutionExtListener
import com.jetbrains.rd.util.lifetime.Lifetime
import com.jetbrains.rider.plugins.unity.model.frontendBackend.FrontendBackendModel

private const val UNITY_PROMPT_REQUEST_ACTION_ID = "Unity.Air.RequestPrompt"

private val LOG = logger<UnityPromptRequestListener>()

/** Opens the Air prompt overlay when the Unity Editor fires [FrontendBackendModel.requestPromptOverlay]. */
internal class UnityPromptRequestListener : SolutionExtListener<FrontendBackendModel> {
    override fun extensionCreated(lifetime: Lifetime, session: ClientProjectSession, model: FrontendBackendModel) {
        val project = session.project
        model.requestPromptOverlay.advise(lifetime) { showOverlay(project) }
    }

    private fun showOverlay(project: Project) {
        val overlayService = project.serviceOrNull<AgentPromptOverlayService>()
        if (overlayService == null) {
            LOG.info("No AgentPromptOverlayService found for the prompt overlay requested from Unity Editor.")
            return
        }
        overlayService.show(
            AgentPromptInvocationData(
                project = project,
                actionId = UNITY_PROMPT_REQUEST_ACTION_ID,
                actionText = null,
                actionPlace = null,
                invokedAtMs = System.currentTimeMillis(),
                defaultContextPolicy = AgentPromptDefaultContextPolicy.NO_IMPLICIT_CONTEXT,
            )
        )
    }
}
