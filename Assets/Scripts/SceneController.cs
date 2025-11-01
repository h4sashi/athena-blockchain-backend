using UnityEngine;
using UnityEngine.UI;
using TMPro;
using UnityEngine.SceneManagement;
using System.Collections;

public class SceneController : MonoBehaviour
{
    [Header("Menu")]
    public GameObject mainMenu;
    public GameObject profileMenu;
    public GameObject binderMenu;
    public GameObject battleMenu;
    public GameObject boosterPackMenu;
    public GameObject bgUI;
    public GameObject backBtn;

    [SerializeField] private bool isMenuOpen = false;
    [SerializeField] private bool isBinderOpen = false;
    [SerializeField] private bool isBoosterPackOpen = false;
    [SerializeField] private bool isBattleOpen = false;

    [Header("Profile Info")]
    public TextMeshProUGUI playerProfileNameText;
    public TMP_InputField playerNameInputField;
    public GameObject editBtn, saveBtn, cameraBtn, profileCurrencyObject;
    public GameObject baseUsernameObject;

    [Header("Username Update Status")]
    public GameObject loadingIndicator;
    public Text statusText;

    [Header("Main Menu Username Display")]
    public TextMeshProUGUI mainMenuUsernameText;
    public TextMeshProUGUI usrDataText;

    private bool isUpdatingUsername = false;

    [Header("Booster Pack UI")]
    public GameObject boosterGameObject;
    public Button openBoosterButton;
    public TextMeshProUGUI boosterCountText;
    public GameObject openingIndicator; // Optional: "Opening..." indicator
    
    private bool hasUnopenedBoosters = false;
    private int unopenedBoosterCount = 0;
    private bool isOpeningBooster = false; // NEW: Track if booster opening is in progress

    void Start()
    {
        // Subscribe to username update events from DualAuthManager
        if (DualAuthManager.Instance != null)
        {
            DualAuthManager.Instance.OnUsernameUpdateComplete += OnUsernameUpdateResult;
        }

       
            SuiContractManager.OnStatusUpdated += HandleContractStatusUpdate;
        
        
        
            SuiContractManager.OnBoosterInventoryUpdated += OnBoosterInventoryUpdated;
        
        
            SuiContractManager.OnBoosterOpened += OnBoosterOpenedResult;
        

        // Update username display when scene starts if user is logged in
        UpdateMainMenuUsername();
        
        // Initialize booster UI
        if (boosterGameObject != null)
        {
            boosterGameObject.SetActive(false);
        }
        
        if (openingIndicator != null)
        {
            openingIndicator.SetActive(false);
        }
        
        // Setup open booster button
        if (openBoosterButton != null)
        {
            openBoosterButton.onClick.AddListener(OnOpenBoosterButtonClicked);
        }
    }

    void OnDestroy()
    {
        // Unsubscribe from events to prevent memory leaks
        if (DualAuthManager.Instance != null)
        {
            DualAuthManager.Instance.OnUsernameUpdateComplete -= OnUsernameUpdateResult;
        }
        
        // Unsubscribe from SuiContractManager events
       
            SuiContractManager.OnStatusUpdated -= HandleContractStatusUpdate;
        
        
            SuiContractManager.OnBoosterInventoryUpdated -= OnBoosterInventoryUpdated;
        
        
       
            SuiContractManager.OnBoosterOpened -= OnBoosterOpenedResult;
        
        
        if (openBoosterButton != null)
        {
            openBoosterButton.onClick.RemoveListener(OnOpenBoosterButtonClicked);
        }
    }

    void Update()
    {

    }

    public void UpdateMainMenuUsername()
    {
        if (DualAuthManager.Instance == null || !DualAuthManager.Instance.IsLoggedIn())
        {
            Debug.Log("User not logged in, skipping username update");
            return;
        }

        string username = DualAuthManager.Instance.GetUsername();
        if (string.IsNullOrEmpty(username))
        {
            Debug.Log("No username available, skipping update");
            return;
        }

        TextMeshProUGUI usernameText = null;

        if (mainMenuUsernameText != null)
        {
            usernameText = mainMenuUsernameText;
            usrDataText = mainMenuUsernameText;
        }
        else
        {
            usernameText = GameObject.Find("usrText")?.GetComponent<TextMeshProUGUI>();

            if (usernameText == null)
            {
                return;
            }
        }

        if (usernameText != null)
        {
            usernameText.text = username;
            playerProfileNameText.text = username;
            Debug.Log($"Updated main menu username to: {username}");
        }
        else
        {
            Debug.LogWarning("Could not find usernameText TextMeshProUGUI in main menu scene");
        }
    }

    public void OpenProfileMenu()
    {
        isMenuOpen = true;
        bgUI.SetActive(true);
        backBtn.SetActive(true);
        profileMenu.SetActive(true);
        binderMenu.SetActive(false);
        mainMenu.SetActive(false);

        if (DualAuthManager.Instance != null && DualAuthManager.Instance.IsLoggedIn())
        {
            string currentUsername = DualAuthManager.Instance.GetUsername();
            if (playerNameInputField != null && !string.IsNullOrEmpty(currentUsername))
            {
                if (playerNameInputField.text.Trim().Length == 0)
                {
                    playerNameInputField.text = currentUsername;
                }
            }
        }
    }

    public void OpenBinderMenu()
    {
        isBinderOpen = true;
        bgUI.SetActive(true);
        backBtn.SetActive(true);
        binderMenu.SetActive(true);
        profileMenu.SetActive(false);
        mainMenu.SetActive(false);
    }

    public void OpenBoosterPackMenu()
    {
        isBoosterPackOpen = true;
        boosterPackMenu.SetActive(true);
        mainMenu.SetActive(false);
        bgUI.SetActive(false);
        backBtn.SetActive(true);
        
        // ALWAYS check for unopened boosters when opening menu
        // This ensures we get fresh data from the server
        Debug.Log("📦 Opening Booster Pack Menu - Checking inventory...");
        CheckForUnopenedBoosters();
    }

    public void OpenBattleMenu()
    {
        isBattleOpen = true;
        mainMenu.SetActive(false);
        bgUI.SetActive(true);
        backBtn.SetActive(true);
        battleMenu.SetActive(true);
    }

    public void BackButton()
    {
        if (isBinderOpen)
        {
            isBinderOpen = false;
            mainMenu.SetActive(true);
            bgUI.SetActive(false);
            binderMenu.SetActive(false);
        }
        else if (isMenuOpen)
        {
            isMenuOpen = false;
            mainMenu.SetActive(true);
            profileMenu.SetActive(false);
            binderMenu.SetActive(false);
        }
        else if (isBoosterPackOpen)
        {
            isBoosterPackOpen = false;
            mainMenu.SetActive(true);
            boosterPackMenu.SetActive(false);
            bgUI.SetActive(false);
            
            // IMPORTANT: Don't deactivate booster UI here
            // It will be updated properly when menu is reopened
        }
        else if (isBattleOpen)
        {
            isBattleOpen = false;
            mainMenu.SetActive(true);
            battleMenu.SetActive(false);
            bgUI.SetActive(false);
        }
    }

    private void CheckForUnopenedBoosters()
    {
        if (!DualAuthManager.Instance.IsLoggedIn())
        {
            Debug.LogWarning("User not logged in, cannot check boosters");
            if (boosterGameObject != null)
            {
                boosterGameObject.SetActive(false);
            }
            return;
        }

        SuiContractManager contractManager = FindObjectOfType<SuiContractManager>();
        if (contractManager == null)
        {
            Debug.LogError("SuiContractManager not found in scene!");
            return;
        }

        Debug.Log("🔍 Polling server for unopened boosters...");
        contractManager.PollUnopenedBoosters();
    }

    // Event callback for booster inventory updates
    private void OnBoosterInventoryUpdated(bool hasBoosters, int count, UnopenedBooster[] boosters)
    {
        Debug.Log($"📊 Booster inventory updated: {count} unopened booster(s)");
        
        // If we're currently opening a booster, don't update the count yet
        // Wait for blockchain confirmation
        if (isOpeningBooster)
        {
            Debug.Log("⏳ Booster opening in progress, keeping UI as-is until confirmation");
            return;
        }
        
        UpdateBoosterUI(hasBoosters, count);
    }

    // Update booster pack UI based on inventory
    public void UpdateBoosterUI(bool hasBoosters, int count)
    {
        hasUnopenedBoosters = hasBoosters;
        unopenedBoosterCount = count;

        if (boosterGameObject != null)
        {
            boosterGameObject.SetActive(hasBoosters);
            Debug.Log($"🎮 Booster GameObject active: {hasBoosters}");
        }

        if (openBoosterButton != null)
        {
            // Disable button if opening in progress
            openBoosterButton.interactable = hasBoosters && !isOpeningBooster;
        }

        if (boosterCountText != null)
        {
            if (isOpeningBooster)
            {
                boosterCountText.text = "Opening...";
            }
            else if (hasBoosters)
            {
                boosterCountText.text = $"Unopened Packs: {count}";
            }
            else
            {
                boosterCountText.text = "No Packs Available";
            }
        }

        if (hasBoosters)
        {
            Debug.Log($"✅ Player has {count} unopened booster pack(s)!");
        }
        else
        {
            Debug.Log("❌ No unopened booster packs available");
        }
    }

    // Handle open booster button click
    private void OnOpenBoosterButtonClicked()
    {
        if (!hasUnopenedBoosters)
        {
            Debug.LogWarning("No unopened boosters available");
            return;
        }

        if (isOpeningBooster)
        {
            Debug.LogWarning("Booster opening already in progress");
            return;
        }

        SuiContractManager contractManager = FindObjectOfType<SuiContractManager>();
        if (contractManager == null)
        {
            Debug.LogError("SuiContractManager not found!");
            return;
        }

        // Set opening state
        isOpeningBooster = true;
        
        // Update UI to show opening state
        if (openingIndicator != null)
        {
            openingIndicator.SetActive(true);
        }
        
        if (boosterCountText != null)
        {
            boosterCountText.text = "Opening...";
        }
        
        if (openBoosterButton != null)
        {
            openBoosterButton.interactable = false;
        }

        Debug.Log("🎴 Opening booster pack...");
        contractManager.OpenBooster();
    }

    // NEW: Handle booster opened result from blockchain
    private void OnBoosterOpenedResult(bool success, string message)
    {
        Debug.Log($"🎴 Booster opened result: {(success ? "SUCCESS" : "FAILED")} - {message}");
        
        if (success)
        {
            // Transaction was submitted successfully
            // Keep the opening state active
            Debug.Log("⏳ Transaction submitted - waiting for blockchain confirmation...");
            
            // Start polling for confirmation
            StartCoroutine(WaitForBoosterOpenConfirmation());
        }
        else
        {
            // Opening failed - reset state immediately
            Debug.LogError($"❌ Booster opening failed: {message}");
            isOpeningBooster = false;
            
            if (openingIndicator != null)
            {
                openingIndicator.SetActive(false);
            }
            
            // Re-check inventory to restore correct state
            CheckForUnopenedBoosters();
        }
    }

    // Wait for blockchain confirmation of booster opening
    private IEnumerator WaitForBoosterOpenConfirmation()
    {
        // Wait for blockchain confirmation (polling will detect the change)
        float maxWaitTime = 60f; // 60 seconds max wait
        float elapsed = 0f;
        
        Debug.Log("⏱️ Waiting for blockchain confirmation...");
        
        while (elapsed < maxWaitTime && isOpeningBooster)
        {
            yield return new WaitForSeconds(3f);
            elapsed += 3f;
            
            // Re-check boosters
            CheckForUnopenedBoosters();
            
            Debug.Log($"⏳ Checking confirmation... ({elapsed:F0}s / {maxWaitTime:F0}s)");
        }
        
        // After timeout or success, reset state
        if (isOpeningBooster)
        {
            Debug.LogWarning("⚠️ Confirmation timeout - resetting state");
            isOpeningBooster = false;
            
            if (openingIndicator != null)
            {
                openingIndicator.SetActive(false);
            }
            
            // Final check
            CheckForUnopenedBoosters();
        }
    }

    // Handle status updates from contract manager
    private void HandleContractStatusUpdate(string message)
    {
        Debug.Log($"📡 Contract Status: {message}");
        
        // Check for successful opening confirmation
        if (message.Contains("Binder created and verified") || 
            message.Contains("Transaction verified") ||
            message.Contains("cards"))
        {
            // Booster was successfully opened and verified
            Debug.Log("✅ Booster opening confirmed!");
            isOpeningBooster = false;
            
            if (openingIndicator != null)
            {
                openingIndicator.SetActive(false);
            }
            
            // Refresh inventory after short delay
            StartCoroutine(RefreshBoostersAfterOpening());
        }
    }

    private IEnumerator RefreshBoostersAfterOpening()
    {
        yield return new WaitForSeconds(2f);
        Debug.Log("🔄 Refreshing booster inventory after opening...");
        CheckForUnopenedBoosters();
    }

    public void EditProfile()
    {
        playerNameInputField.gameObject.SetActive(true);
        editBtn.SetActive(false);
        saveBtn.SetActive(true);
        cameraBtn.SetActive(true);
        profileCurrencyObject.SetActive(false);
        baseUsernameObject.SetActive(false);

        UpdateStatusText("", false);
    }

    public void SaveProfile()
    {
        if (isUpdatingUsername)
        {
            Debug.Log("Username update already in progress...");
            return;
        }

        string username = playerNameInputField.text?.Trim();
        
        if (string.IsNullOrEmpty(username))
        {
            UpdateStatusText("Please enter a valid username", true);
            Debug.LogError("Please enter a valid username");
            return;
        }
        else if (username.Length < 3 || username.Length > 15)
        {
            UpdateStatusText("Username must be between 3 and 15 characters", true);
            Debug.LogError("Username must be between 3 and 15 characters");
            return;
        }
        else if (!System.Text.RegularExpressions.Regex.IsMatch(username, "^[a-zA-Z0-9_]+$"))
        {
            UpdateStatusText("Username can only contain letters, numbers, and underscores", true);
            Debug.LogError("Username can only contain letters, numbers, and underscores");
            return;
        }

        if (DualAuthManager.Instance == null)
        {
            UpdateStatusText("Authentication manager not found", true);
            Debug.LogError("DualAuthManager instance not found");
            return;
        }

        if (!DualAuthManager.Instance.IsLoggedIn())
        {
            UpdateStatusText("You must be logged in to update username", true);
            Debug.LogError("User is not logged in");
            return;
        }

        string currentUsername = DualAuthManager.Instance.GetUsername();
        if (username == currentUsername)
        {
            UpdateStatusText("Username is the same as current", true);
            Debug.Log("Username is the same as current username");
            
            FinishProfileEdit(false);
            return;
        }

        isUpdatingUsername = true;
        UpdateStatusText("Updating username...", false);
        ShowLoadingState(true);

        Debug.Log($"Updating username from '{currentUsername}' to '{username}'");
        
        DualAuthManager.Instance.UpdateUsername(username);
    }

    private void OnUsernameUpdateResult(bool success, string message)
    {
        isUpdatingUsername = false;
        ShowLoadingState(false);

        if (success)
        {
            UpdateStatusText("Username updated successfully!", false);
            Debug.Log("Username update successful");
            
            UpdateMainMenuUsername();
            
            Invoke(nameof(FinishProfileEditSuccess), 1.5f);
        }
        else
        {
            UpdateStatusText($"Update failed: {message}", true);
            Debug.LogError($"Username update failed: {message}");
        }
    }

    private void FinishProfileEditSuccess()
    {
        FinishProfileEdit(true);
    }

    private void FinishProfileEdit(bool wasSuccessful)
    {
        playerNameInputField.gameObject.SetActive(false);
        editBtn.SetActive(true);
        saveBtn.SetActive(false);
        cameraBtn.SetActive(false);
        profileCurrencyObject.SetActive(true);
        baseUsernameObject.SetActive(true);

        if (wasSuccessful)
        {
            UpdateStatusText("", false);
        }
    }

    private void ShowLoadingState(bool isLoading)
    {
        if (loadingIndicator != null)
        {
            loadingIndicator.SetActive(isLoading);
        }

        if (saveBtn != null)
        {
            saveBtn.GetComponent<Button>().interactable = !isLoading;
        }
    }

    private void UpdateStatusText(string message, bool isError)
    {
        if (statusText != null)
        {
            statusText.text = message;
            statusText.color = isError ? Color.red : Color.green;
        }
    }
}