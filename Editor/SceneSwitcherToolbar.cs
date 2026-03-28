using System;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UIElements;

namespace Cometores.EditorTools
{
    [InitializeOnLoad]
    public static class SceneSwitcherToolbar
    {
        private const string FetchAllScenesPreferenceKey = "SceneSwitcher_FetchAllScenes";
        private const string NotInBuildIndexSuffix = " (not in build index)";
        private const float PositionOffset = 180f;
        private const float DropdownBoxHeight = 20f;
        private const float DropdownWidth = 150f;

        private static string[] _sceneNames = Array.Empty<string>();
        private static int _selectedIndex;
        private static string _lastActiveScene = string.Empty;
        private static VisualElement _toolbarUi;

        private static bool FetchAllScenes
        {
            get => EditorPrefs.GetBool(FetchAllScenesPreferenceKey, false);
            set => EditorPrefs.SetBool(FetchAllScenesPreferenceKey, value);
        }

        static SceneSwitcherToolbar()
        {
            RefreshSceneList();
            SelectCurrentScene();

            EditorSceneManager.activeSceneChangedInEditMode += (_, _) => UpdateSceneSelection();
            EditorApplication.playModeStateChanged += OnPlayModeChanged;
            EditorApplication.delayCall += AddToolbarUi;
        }

        private static void AddToolbarUi()
        {
            Type toolbarType = typeof(Editor).Assembly.GetType("UnityEditor.Toolbar");
            if (toolbarType == null)
                return;

            UnityEngine.Object[] toolbars = Resources.FindObjectsOfTypeAll(toolbarType);
            if (toolbars.Length == 0)
                return;

            object toolbar = toolbars[0];
            FieldInfo rootField = toolbarType.GetField("m_Root", BindingFlags.NonPublic | BindingFlags.Instance);
            if (rootField == null)
                return;

            VisualElement root = rootField.GetValue(toolbar) as VisualElement;
            if (root == null)
                return;

            VisualElement leftContainer = root.Q("ToolbarZoneLeftAlign");
            if (leftContainer == null)
                return;

            if (_toolbarUi != null)
            {
                if (_toolbarUi.parent == leftContainer)
                    leftContainer.Remove(_toolbarUi);
                else
                    _toolbarUi.RemoveFromHierarchy();
            }

            _toolbarUi = new IMGUIContainer(DrawGui);
            _toolbarUi.style.marginLeft = PositionOffset;

            leftContainer.Add(_toolbarUi);
        }

        private static void DrawGui()
        {
            CheckAndRefreshScenes();

            if (_selectedIndex >= _sceneNames.Length)
                _selectedIndex = 0;

            bool isPlaying = EditorApplication.isPlaying;

            GUILayout.BeginHorizontal();

            EditorGUI.BeginDisabledGroup(isPlaying);

            bool newFetchAllScenes = GUILayout.Toggle(
                FetchAllScenes,
                "All Scenes",
                "Button",
                GUILayout.Height(DropdownBoxHeight));

            if (newFetchAllScenes != FetchAllScenes)
            {
                FetchAllScenes = newFetchAllScenes;
                RefreshSceneList();
                SelectCurrentScene();
            }

            GUIStyle popupStyle = new GUIStyle(EditorStyles.popup)
            {
                fixedHeight = DropdownBoxHeight
            };

            int newIndex = EditorGUILayout.Popup(
                _selectedIndex,
                _sceneNames,
                popupStyle,
                GUILayout.Width(DropdownWidth),
                GUILayout.Height(DropdownBoxHeight));

            if (newIndex != _selectedIndex)
            {
                _selectedIndex = newIndex;
                LoadScene(_sceneNames[_selectedIndex]);
            }

            EditorGUI.EndDisabledGroup();
            GUILayout.EndHorizontal();
        }

        private static void RefreshSceneList()
        {
            _sceneNames = GetAvailableSceneNames();
        }

        private static void CheckAndRefreshScenes()
        {
            string[] currentScenes = GetAvailableSceneNames();

            if (!currentScenes.SequenceEqual(_sceneNames))
            {
                _sceneNames = currentScenes;
                SelectCurrentScene();
            }
        }

        private static string[] GetAvailableSceneNames()
        {
            if (FetchAllScenes)
            {
                return Directory.GetFiles("Assets", "*.unity", SearchOption.AllDirectories)
                    .Select(Path.GetFileNameWithoutExtension)
                    .ToArray();
            }

            return EditorBuildSettings.scenes
                .Where(scene => scene.enabled)
                .Select(scene => Path.GetFileNameWithoutExtension(scene.path))
                .ToArray();
        }

        private static void SelectCurrentScene()
        {
            string currentScene = Path.GetFileNameWithoutExtension(EditorSceneManager.GetActiveScene().path);
            int index = Array.IndexOf(_sceneNames, currentScene);

            if (index >= 0)
            {
                _selectedIndex = index;
                _lastActiveScene = currentScene;
                return;
            }

            string notInBuildSceneName = currentScene + NotInBuildIndexSuffix;
            _sceneNames = new[] { notInBuildSceneName }.Concat(_sceneNames).ToArray();
            _selectedIndex = 0;
            _lastActiveScene = currentScene;
        }

        private static void UpdateSceneSelection()
        {
            string currentScene = Path.GetFileNameWithoutExtension(EditorSceneManager.GetActiveScene().path);
            if (currentScene == _lastActiveScene)
                return;

            _lastActiveScene = currentScene;
            _sceneNames = _sceneNames
                .Where(name => !name.EndsWith(NotInBuildIndexSuffix, StringComparison.Ordinal))
                .ToArray();

            SelectCurrentScene();
        }

        private static void LoadScene(string sceneName)
        {
            string normalizedSceneName = sceneName.EndsWith(NotInBuildIndexSuffix, StringComparison.Ordinal)
                ? sceneName[..^NotInBuildIndexSuffix.Length]
                : sceneName;

            string scenePath = FetchAllScenes
                ? Directory.GetFiles("Assets", "*.unity", SearchOption.AllDirectories)
                    .FirstOrDefault(path => Path.GetFileNameWithoutExtension(path) == normalizedSceneName)
                : EditorBuildSettings.scenes
                    .FirstOrDefault(scene =>
                        scene.enabled &&
                        Path.GetFileNameWithoutExtension(scene.path) == normalizedSceneName)
                    ?.path;

            if (string.IsNullOrEmpty(scenePath))
            {
                Debug.LogError($"[SceneSwitcherToolbar] Scene not found: {normalizedSceneName}");
                return;
            }

            if (EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                EditorSceneManager.OpenScene(scenePath);
        }

        private static void OnPlayModeChanged(PlayModeStateChange state)
        {
            if (state == PlayModeStateChange.EnteredPlayMode ||
                state == PlayModeStateChange.ExitingPlayMode)
            {
                EditorApplication.delayCall += AddToolbarUi;
            }
        }
    }
}