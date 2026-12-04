using ResortEmpire.Save;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace ResortEmpire.UI
{
    /// <summary>
    /// Pause menu of the GameWorld scene. The pause button freezes the game and opens the menu with
    /// the volume settings; <c>Resume</c> continues the game and <c>Main Menu</c> saves and leaves.
    /// </summary>
    public sealed class PauseMenu : MonoBehaviour
    {
        [SerializeField] private GameObject menu;
        [SerializeField] private Button pauseButton;
        [SerializeField] private Button resumeButton;
        [SerializeField] private Button mainMenuButton;
        [SerializeField] private GameSaver gameSaver;
        [SerializeField] private string mainMenuScene = SceneNames.MainMenu;

        private void Awake()
        {
            menu.SetActive(false);
        }

        private void OnEnable()
        {
            pauseButton.onClick.AddListener(Open);
            resumeButton.onClick.AddListener(Resume);
            mainMenuButton.onClick.AddListener(LeaveToMainMenu);
        }

        private void OnDisable()
        {
            pauseButton.onClick.RemoveListener(Open);
            resumeButton.onClick.RemoveListener(Resume);
            mainMenuButton.onClick.RemoveListener(LeaveToMainMenu);
        }

        private void OnDestroy()
        {
            Time.timeScale = 1f;
        }

        private void Open()
        {
            Time.timeScale = 0f;
            menu.transform.SetAsLastSibling();
            menu.SetActive(true);
        }

        private void Resume()
        {
            menu.SetActive(false);
            Time.timeScale = 1f;
        }

        private void LeaveToMainMenu()
        {
            Time.timeScale = 1f;
            if (gameSaver != null) gameSaver.Save();
            SceneManager.LoadScene(mainMenuScene);
        }
    }
}
