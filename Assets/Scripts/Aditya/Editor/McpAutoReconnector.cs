#if UNITY_EDITOR
using UnityEditor;
using UnityEngine;
using MCPForUnity.Editor.Services;

[InitializeOnLoad]
public static class McpAutoReconnector
{
    static McpAutoReconnector()
    {
        EditorApplication.delayCall += TriggerConnect;
    }

    [MenuItem("Tools/Aditya/Reconnect MCP Bridge", priority = 100)]
    public static void TriggerConnect()
    {
        ConnectInternal();
    }

    private static async void ConnectInternal()
    {
        try
        {
            if (MCPServiceLocator.Bridge != null)
            {
                Debug.Log("[McpAutoReconnector] Starting MCP Bridge...");
                bool started = await MCPServiceLocator.Bridge.StartAsync();
                Debug.Log($"[McpAutoReconnector] MCP Bridge StartAsync result: {started}");
            }
        }
        catch (System.Exception e)
        {
            Debug.LogWarning($"[McpAutoReconnector] Failed to auto-connect: {e.Message}");
        }
    }
}
#endif
