using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace DprBus.Map
{
    public static class OsmPreviewMenu
    {
        [MenuItem("DPR Bus/Preview OSM road map")]
        public static void OpenPreview()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            new GameObject("Debaltsevo OSM Road Preview").AddComponent<OsmMapPreview>();
            EditorApplication.EnterPlaymode();
        }
    }
}
