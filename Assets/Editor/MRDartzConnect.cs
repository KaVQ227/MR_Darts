using MCPForUnity.Editor.Services.Transport.Transports;
using UnityEditor;

[InitializeOnLoad]
internal static class MRDartzConnect
{
    static MRDartzConnect()
    {
        if (AssetDatabase.IsAssetImportWorkerProcess()) return;
        EditorApplication.delayCall += Connect;
    }

    private static void Connect()
    {
        if (!StdioBridgeHost.IsRunning)
            MCPForUnity.Editor.McpCiBoot.StartStdioForCi();
    }
}