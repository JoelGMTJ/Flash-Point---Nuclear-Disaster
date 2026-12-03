using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// Deja lista la conexión con el servidor:
//  - Permite http:// (Unity lo bloquea por defecto y el servidor local no usa https).
//  - Pone ServerConnection y ServerStateApplier en el objeto Managers de la escena.
// Se corre solo al abrir el proyecto si falta algo, o con Tools > Flash Point > Configurar conexión con el servidor.
[InitializeOnLoad]
public static class ServerConnectionSetup
{
    static ServerConnectionSetup()
    {
        EditorApplication.delayCall += () =>
        {
            if (!EditorApplication.isPlayingOrWillChangePlaymode) Setup(false);
        };
    }

    [MenuItem("Tools/Flash Point/Configurar conexión con el servidor")]
    private static void SetupMenu() => Setup(true);

    private static void Setup(bool verbose)
    {
        if (PlayerSettings.insecureHttpOption != InsecureHttpOption.AlwaysAllowed)
        {
            PlayerSettings.insecureHttpOption = InsecureHttpOption.AlwaysAllowed;
            AssetDatabase.SaveAssets();
            Debug.Log("Conexión con el servidor: se permitió http:// (Player Settings > Allow downloads over HTTP).");
        }

        GameObject managers = GameObject.Find("Managers");
        if (managers == null)
        {
            if (verbose) Debug.LogWarning("No se encontró el objeto Managers en la escena abierta.");
            return;
        }
        bool changed = false;
        var applier = managers.GetComponent<ServerStateApplier>();
        if (applier == null) { applier = Undo.AddComponent<ServerStateApplier>(managers); changed = true; }
        var connection = managers.GetComponent<ServerConnection>();
        if (connection == null)
        {
            connection = Undo.AddComponent<ServerConnection>(managers);
            var so = new SerializedObject(connection);
            so.FindProperty("applier").objectReferenceValue = applier;
            so.ApplyModifiedPropertiesWithoutUndo();
            changed = true;
        }
        if (changed)
        {
            EditorSceneManager.MarkSceneDirty(managers.scene);
            EditorSceneManager.SaveScene(managers.scene);
            Debug.Log("Conexión con el servidor: se agregaron ServerConnection y ServerStateApplier a Managers.");
        }
        else if (verbose) Debug.Log("Conexión con el servidor: ya estaba configurada.");
    }
}
