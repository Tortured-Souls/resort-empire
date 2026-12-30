using ResortEmpire.Save;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace ResortEmpire.UI
{
    /// <summary>Settings screen: deleting the saved game and returning to the main menu. The volume sliders use <see cref="VolumeSliders"/>.</summary>
    public sealed class SettingsController : MonoBehaviour
    {
        [SerializeField] private string mainMenuScene = SceneNames.MainMenu;
        [SerializeField] private GameObject purgeConfirmDialog;

        private void Awake()
        {
            purgeConfirmDialog.SetActive(false);
        }

        /// <summary>Opens the dialog that asks the player to confirm deleting the saved game.</summary>
        public void RequestPurgeSavedProgress()
        {
            purgeConfirmDialog.SetActive(true);
        }

        /// <summary>Deletes the saved game, so the next Play starts a new resort, and tells the player it is gone.</summary>
        public void ConfirmPurgeSavedProgress()
        {
            SaveStorage.Delete(SaveStorage.DefaultPath);
            purgeConfirmDialog.SetActive(false);
            Notifications.Show("Saved progress deleted", "Your next game starts with a new resort.");
        }

        /// <summary>Closes the confirmation dialog and keeps the saved game.</summary>
        public void CancelPurgeSavedProgress()
        {
            purgeConfirmDialog.SetActive(false);
        }

        /// <summary>Returns to the main menu scene.</summary>
        public void BackToMainMenu()
        {
            SceneManager.LoadScene(mainMenuScene);
        }
    }
}
