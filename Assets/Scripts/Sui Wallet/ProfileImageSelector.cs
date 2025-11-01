using UnityEngine;
using UnityEngine.UI;
using System.Collections;
using System;

/// <summary>
/// Manages profile image selection and binder creation
/// DUAL PURPOSE:
/// 1. Before binder exists: Buttons create binder (profile images hidden)
/// 2. After binder exists: Buttons change profile image (profile images visible)
/// </summary>
public class ProfileImageSelector : MonoBehaviour
{
    [Header("Binder/Profile Configuration")]
    [Tooltip("Array of 12 binder buttons in order (also used for profile selection after binder exists)")]
    [SerializeField] private Button[] binderButtons = new Button[12];

    [Tooltip("Array of 12 profile IMAGE SPRITES in order (profileIMG_1 to profileIMG_12) - Hidden until binder exists")]
    [SerializeField] private Image[] profileImages = new Image[12];

    [Header("Integration")]
    [SerializeField] private SuiContractManager contractManager;

    [Header("Visual Feedback (Optional)")]
    [SerializeField] private float buttonPressScale = 0.95f;
    [SerializeField] private float buttonPressDuration = 0.1f;

    // State management
    private bool isProcessing = false;
    private string pendingProfileId;
    private string currentActiveProfileId; // Track which profile image is currently active

    // Events
    public static event Action<string> OnBinderButtonClicked;
    public static event Action<string> OnProfileImageChanged;
    public static event Action<bool, string> OnProfileImageUpdateComplete; // success, profileImageId

    private void Awake()
    {
        ValidateSetup();

        if (contractManager == null)
        {
            contractManager = FindObjectOfType<SuiContractManager>();
        }
    }

    private void Start()
    {
        SetupButtons();

        // IMPORTANT: Binder buttons always active/clickable from start
        SetButtonsInteractable(true);

        // Profile images hidden until binder exists
        SetAllProfileImagesActive(false);

        // DELAYED CHECK: Wait for SuiContractManager to complete its async checks
        StartCoroutine(DelayedInitialCheck());
    }

    private IEnumerator DelayedInitialCheck()
    {
        // Wait for SuiContractManager to complete its initial binder status check
        yield return new WaitForSeconds(1.5f);

        // Now check binder status
        CheckBinderStatusAndUpdateUI();
    }

    private void OnEnable()
    {
        // Subscribe to all relevant binder events
        SuiContractManager.OnBinderVerified += HandleBinderVerified;
        SuiContractManager.OnBinderStatusChecked += HandleBinderStatusChecked;
    }

    private void OnDisable()
    {
        SuiContractManager.OnBinderVerified -= HandleBinderVerified;
        SuiContractManager.OnBinderStatusChecked -= HandleBinderStatusChecked;
    }

    private void OnDestroy()
    {
        CleanupButtons();
    }

    private void ValidateSetup()
    {
        if (binderButtons == null || binderButtons.Length != 12)
        {
            Debug.LogError("ProfileImageSelector requires exactly 12 binder buttons!");
            return;
        }

        if (profileImages == null || profileImages.Length != 12)
        {
            Debug.LogError("ProfileImageSelector requires exactly 12 profile image sprites!");
            return;
        }

        int missingButtons = 0;
        for (int i = 0; i < binderButtons.Length; i++)
        {
            if (binderButtons[i] == null)
            {
                Debug.LogError($"Binder button at index {i} (profile_{i + 1}) is not assigned!");
                missingButtons++;
            }
        }

        int missingImages = 0;
        for (int i = 0; i < profileImages.Length; i++)
        {
            if (profileImages[i] == null)
            {
                Debug.LogError($"Profile image at index {i} (profileIMG_{i + 1}) is not assigned!");
                missingImages++;
            }
        }

        if (missingButtons > 0)
        {
            Debug.LogError($"Missing {missingButtons} binder buttons! Please assign all 12 buttons in the inspector.");
        }

        if (missingImages > 0)
        {
            Debug.LogError($"Missing {missingImages} profile images! Please assign all 12 image sprites in the inspector.");
        }

        Debug.Log("Binder Button to Profile Image Mapping:");
        for (int i = 0; i < 12; i++)
        {
            string buttonName = binderButtons[i] != null ? binderButtons[i].name : "NULL";
            string imageName = profileImages[i] != null ? profileImages[i].name : "NULL";
            Debug.Log($"Index {i}: Button '{buttonName}' → Image '{imageName}' (profile_{i + 1})");
        }
    }

    private void SetupButtons()
    {
        for (int i = 0; i < binderButtons.Length; i++)
        {
            if (binderButtons[i] == null) continue;

            int buttonIndex = i; // Capture for closure
            binderButtons[i].onClick.AddListener(() => onBinderButtonClicked(buttonIndex));
        }
    }

    private void CleanupButtons()
    {
        for (int i = 0; i < binderButtons.Length; i++)
        {
            if (binderButtons[i] != null)
            {
                binderButtons[i].onClick.RemoveAllListeners();
            }
        }
    }

    private void CheckBinderStatusAndUpdateUI()
    {
        if (contractManager == null)
        {
            Debug.LogWarning("Contract Manager is null, cannot check binder status");
            return;
        }

        bool hasBinder = contractManager.HasVerifiedBinder();

        Debug.Log($"✨ ProfileImageSelector: Binder status check: HasBinder={hasBinder}, " +
                  $"hasActiveBinder={contractManager.hasActiveBinder}, " +
                  $"currentBinderId={contractManager.currentBinderId}");

        // Buttons are ALWAYS active (for creating binder or changing profile)
        SetButtonsInteractable(true);

        if (hasBinder)
        {
            Debug.Log("✅ Binder exists - Fetching and displaying user's profile image");

            // Fetch the user's profile image from server
            StartCoroutine(FetchAndDisplayProfileImage());
        }
        else
        {
            Debug.Log("🎮 No binder yet - Buttons function as binder creators (images hidden)");
            SetAllProfileImagesActive(false);
        }
    }

    // NEW: Fetch user's profile image from database
    private IEnumerator FetchAndDisplayProfileImage()
    {
        string walletAddress = contractManager.GetCurrentWalletAddress();

        if (string.IsNullOrEmpty(walletAddress))
        {
            Debug.LogError("No wallet address available to fetch profile image");
            yield break;
        }

        string serverUrl = contractManager.serverUrl;
        using (UnityEngine.Networking.UnityWebRequest webRequest =
               UnityEngine.Networking.UnityWebRequest.Get($"{serverUrl}/get-profile-image/{walletAddress}"))
        {
            webRequest.timeout = 10;
            yield return webRequest.SendWebRequest();

            if (webRequest.result == UnityEngine.Networking.UnityWebRequest.Result.Success)
            {
                try
                {
                    var response = JsonUtility.FromJson<GetProfileImageResponse>(webRequest.downloadHandler.text);

                    if (response.success && !string.IsNullOrEmpty(response.profileImageId))
                    {
                        Debug.Log($"📸 User's profile image: {response.profileImageId}");

                        // Activate only this specific profile image
                        ActivateSingleProfileImage(response.profileImageId);
                        currentActiveProfileId = response.profileImageId;
                    }
                    else
                    {
                        Debug.LogWarning("No profile image found, using default: profile_1");
                        ActivateSingleProfileImage("profile_1");
                        currentActiveProfileId = "profile_1";
                    }
                }
                catch (Exception e)
                {
                    Debug.LogError($"Error parsing profile image response: {e.Message}");
                    // Fallback to profile_1
                    ActivateSingleProfileImage("profile_1");
                    currentActiveProfileId = "profile_1";
                }
            }
            else
            {
                Debug.LogError($"Failed to fetch profile image: {webRequest.error}");
                // Fallback to profile_1
                ActivateSingleProfileImage("profile_1");
                currentActiveProfileId = "profile_1";
            }
        }
    }

    // NEW: Activate only a specific profile image by its ID
    private void ActivateSingleProfileImage(string profileId)
    {
        Debug.Log($"🖼️ Activating ONLY profile image: {profileId}");

        // Parse profile ID to get index (profile_1 -> index 0, profile_2 -> index 1, etc.)
        int targetIndex = -1;
        if (profileId.StartsWith("profile_"))
        {
            string numberStr = profileId.Substring(8); // Skip "profile_"
            if (int.TryParse(numberStr, out int profileNumber))
            {
                targetIndex = profileNumber - 1; // Convert to 0-based index
            }
        }

        if (targetIndex < 0 || targetIndex >= profileImages.Length)
        {
            Debug.LogError($"Invalid profile ID: {profileId}");
            return;
        }

        // Deactivate ALL images first
        for (int i = 0; i < profileImages.Length; i++)
        {
            if (profileImages[i] != null)
            {
                profileImages[i].gameObject.SetActive(false);
            }
        }

        // Activate ONLY the target image
        if (profileImages[targetIndex] != null)
        {
            profileImages[targetIndex].gameObject.SetActive(true);
            Debug.Log($"✅ Profile image activated: {profileId} (index {targetIndex})");
        }
        else
        {
            Debug.LogError($"Profile image at index {targetIndex} is null!");
        }
    }

    // Handle the binder status check event
    private void HandleBinderStatusChecked(bool success, BinderStatusResponse response)
    {
        if (success && response != null)
        {
            Debug.Log($"📡 ProfileImageSelector received binder status event: hasBinder={response.hasBinder}");

            // Update UI based on the status check result
            CheckBinderStatusAndUpdateUI();
        }
    }

    // Handle when binder is verified (from creation or polling)
    private void HandleBinderVerified(bool success, string binderId, string message)
    {
        if (success)
        {
            Debug.Log($"✅ ProfileImageSelector: Binder verified - ID: {binderId}");

            // If we have a pending profile ID from creation, update it and display
            if (!string.IsNullOrEmpty(pendingProfileId))
            {
                Debug.Log($"Setting initial profile image to: {pendingProfileId}");
                StartCoroutine(UpdateProfileImageOnServer(pendingProfileId));

                // Display the selected image immediately
                ActivateSingleProfileImage(pendingProfileId);
                currentActiveProfileId = pendingProfileId;
            }
            else
            {
                // Fetch and display the user's current profile image
                StartCoroutine(FetchAndDisplayProfileImage());
            }
        }
    }


    private void onBinderButtonClicked(int buttonIndex)
    {
        if (isProcessing)
        {
            Debug.Log("Operation already in progress");
            return;
        }

        string profileId = $"profile_{buttonIndex + 1}";

        // Visual feedback
        StartCoroutine(ButtonPressAnimation(buttonIndex));

        // Fire event
        OnBinderButtonClicked?.Invoke(profileId);

        // Check if binder exists to determine action
        bool hasBinder = contractManager != null && contractManager.HasVerifiedBinder();

        if (hasBinder)
        {
            // ✅ USER HAS BINDER - UPDATE PROFILE IMAGE (NOT CREATE NEW BINDER)
            Debug.Log($"🖼️ User has binder (ID: {contractManager.currentBinderId}) - Updating profile image to {profileId}");

            // Update profile image on server
            UpdateProfileImage(profileId);

            // Update UI immediately for better UX
            ActivateSingleProfileImage(profileId);
            currentActiveProfileId = profileId;
        }
        else
        {
            // ✅ NO BINDER - CREATE NEW BINDER WITH THIS PROFILE
            Debug.Log($"🆕 No binder found - Creating binder with {profileId}");
            CreateBinderWithProfile(profileId);
        }
    }


    private IEnumerator ButtonPressAnimation(int buttonIndex)
    {
        if (binderButtons[buttonIndex] == null) yield break;

        Transform buttonTransform = binderButtons[buttonIndex].transform;
        Vector3 originalScale = buttonTransform.localScale;
        Vector3 pressedScale = originalScale * buttonPressScale;

        // Press down
        float elapsed = 0f;
        while (elapsed < buttonPressDuration)
        {
            elapsed += Time.deltaTime;
            float t = elapsed / buttonPressDuration;
            buttonTransform.localScale = Vector3.Lerp(originalScale, pressedScale, t);
            yield return null;
        }

        // Release
        elapsed = 0f;
        while (elapsed < buttonPressDuration)
        {
            elapsed += Time.deltaTime;
            float t = elapsed / buttonPressDuration;
            buttonTransform.localScale = Vector3.Lerp(pressedScale, originalScale, t);
            yield return null;
        }

        buttonTransform.localScale = originalScale;
    }

    private void CreateBinderWithProfile(string profileId)
    {
        if (contractManager == null)
        {
            Debug.LogError("SuiContractManager not found!");
            return;
        }

        if (!contractManager.IsUserLoggedIn())
        {
            Debug.LogError("User must be logged in to create binder");
            return;
        }

        if (contractManager.hasActiveBinder)
        {
            Debug.Log("User already has an active binder");
            return;
        }

        isProcessing = true;
        pendingProfileId = profileId;

        Debug.Log($"🎯 ProfileImageSelector: Creating binder with initial profile: {profileId}");

        // Store pending profile for post-verification
        PlayerPrefs.SetString("PendingProfileImageId", profileId);
        PlayerPrefs.Save();

        // CRITICAL: Call the binder creation coroutine directly
        string walletAddress = contractManager.GetCurrentWalletAddress();
        string username = contractManager.GetCurrentUsername();

        if (!string.IsNullOrEmpty(walletAddress) && !string.IsNullOrEmpty(username))
        {
            StartCoroutine(CreateBinderDirectly(walletAddress, username, username));
        }
        else
        {
            Debug.LogError("Invalid wallet address or username");
            isProcessing = false;
        }
    }

    private IEnumerator CreateBinderDirectly(string walletAddress, string username, string displayName)
    {
        Debug.Log($"🔧 ProfileImageSelector: Starting direct binder creation coroutine");

        contractManager.InvokeStatusUpdate("Creating binder transaction...");

        CreateBinderRequest request = new CreateBinderRequest
        {
            walletAddress = walletAddress,
            username = username,
            displayName = displayName
        };

        string json = JsonUtility.ToJson(request);

        using (UnityEngine.Networking.UnityWebRequest webRequest = new UnityEngine.Networking.UnityWebRequest($"{contractManager.serverUrl}/create-binder", "POST"))
        {
            byte[] bodyRaw = System.Text.Encoding.UTF8.GetBytes(json);
            webRequest.uploadHandler = new UnityEngine.Networking.UploadHandlerRaw(bodyRaw);
            webRequest.downloadHandler = new UnityEngine.Networking.DownloadHandlerBuffer();
            webRequest.SetRequestHeader("Content-Type", "application/json");
            webRequest.timeout = 30;

            yield return webRequest.SendWebRequest();

            if (webRequest.result == UnityEngine.Networking.UnityWebRequest.Result.Success)
            {
                try
                {
                    CreateBinderResponse response = JsonUtility.FromJson<CreateBinderResponse>(webRequest.downloadHandler.text);

                    if (response.success && !string.IsNullOrEmpty(response.txBlock))
                    {
                        Debug.Log("✅ ProfileImageSelector: Binder creation transaction prepared successfully");
                        contractManager.InvokeStatusUpdate("Transaction ready - opening wallet...");
                        contractManager.InvokeBinderCreated(true, response.message);

                        // Execute transaction
                        contractManager.ExecuteTransactionInBrowser(response.txBlock);
                    }
                    else
                    {
                        string errorMsg = response.error ?? "Unknown error occurred";
                        Debug.LogError($"❌ ProfileImageSelector: Binder creation failed: {errorMsg}");

                        contractManager.InvokeStatusUpdate($"Binder creation failed: {errorMsg}");
                        contractManager.InvokeBinderCreated(false, errorMsg);
                        isProcessing = false;
                    }
                }
                catch (Exception e)
                {
                    Debug.LogError($"❌ ProfileImageSelector: Error parsing binder creation response: {e.Message}");
                    contractManager.InvokeStatusUpdate("Error parsing response");
                    contractManager.InvokeBinderCreated(false, "Error parsing response");
                    isProcessing = false;
                }
            }
            else
            {
                Debug.LogError($"❌ ProfileImageSelector: Binder creation request failed: {webRequest.error}");
                contractManager.InvokeStatusUpdate($"Request failed: {webRequest.error}");
                contractManager.InvokeBinderCreated(false, webRequest.error);

                isProcessing = false;
            }
        }
    }

    private void UpdateProfileImage(string profileId)
    {
        isProcessing = true;
        StartCoroutine(UpdateProfileImageOnServer(profileId));
    }

    private IEnumerator UpdateProfileImageOnServer(string profileId)
    {
        string walletAddress = contractManager.GetCurrentWalletAddress();

        if (string.IsNullOrEmpty(walletAddress))
        {
            Debug.LogError("No wallet address available");
            isProcessing = false;
            OnProfileImageUpdateComplete?.Invoke(false, profileId);
            yield break;
        }

        string serverUrl = contractManager.serverUrl;
        string json = JsonUtility.ToJson(new UpdateProfileImageRequest
        {
            walletAddress = walletAddress,
            profileImageId = profileId
        });

        Debug.Log($"Updating profile image on server: {profileId} for wallet: {walletAddress}");

        using (UnityEngine.Networking.UnityWebRequest webRequest =
               new UnityEngine.Networking.UnityWebRequest($"{serverUrl}/update-profile-image", "POST"))
        {
            byte[] bodyRaw = System.Text.Encoding.UTF8.GetBytes(json);
            webRequest.uploadHandler = new UnityEngine.Networking.UploadHandlerRaw(bodyRaw);
            webRequest.downloadHandler = new UnityEngine.Networking.DownloadHandlerBuffer();
            webRequest.SetRequestHeader("Content-Type", "application/json");
            webRequest.timeout = 30;

            yield return webRequest.SendWebRequest();

            if (webRequest.result == UnityEngine.Networking.UnityWebRequest.Result.Success)
            {
                try
                {
                    UpdateProfileImageResponse response =
                        JsonUtility.FromJson<UpdateProfileImageResponse>(webRequest.downloadHandler.text);

                    if (response.success)
                    {
                        Debug.Log($"✅ Profile image updated successfully: {profileId}");
                        OnProfileImageUpdateComplete?.Invoke(true, profileId);

                        // Clear pending profile
                        PlayerPrefs.DeleteKey("PendingProfileImageId");
                        pendingProfileId = null;
                    }
                    else
                    {
                        Debug.LogError($"Profile image update failed: {response.error}");
                        OnProfileImageUpdateComplete?.Invoke(false, profileId);
                    }
                }
                catch (Exception e)
                {
                    Debug.LogError($"Error parsing profile update response: {e.Message}");
                    OnProfileImageUpdateComplete?.Invoke(false, profileId);
                }
            }
            else
            {
                Debug.LogError($"Profile image update request failed: {webRequest.error}");
                OnProfileImageUpdateComplete?.Invoke(false, profileId);
            }
        }

        isProcessing = false;
    }

    // Control methods - buttons vs images
    private void SetButtonsInteractable(bool interactable)
    {
        foreach (Button button in binderButtons)
        {
            if (button != null)
            {
                button.interactable = interactable;
            }
        }
    }

    // OLD METHOD - kept for backwards compatibility but renamed
    private void SetAllProfileImagesActive(bool active)
    {
        Debug.Log($"🖼️ Setting ALL profile IMAGE SPRITES: {(active ? "✅ VISIBLE" : "❌ HIDDEN")}");

        for (int i = 0; i < profileImages.Length; i++)
        {
            if (profileImages[i] != null)
            {
                profileImages[i].gameObject.SetActive(active);
            }
        }
    }

    // Public utility methods
    public Sprite GetProfileSprite(int index)
    {
        if (index >= 0 && index < profileImages.Length && profileImages[index] != null)
        {
            return profileImages[index].sprite;
        }
        return null;
    }

    public Sprite GetProfileSpriteById(string profileId)
    {
        if (profileId.StartsWith("profile_"))
        {
            string numberStr = profileId.Substring(8);
            if (int.TryParse(numberStr, out int profileNumber))
            {
                if (profileNumber >= 1 && profileNumber <= 12)
                {
                    return GetProfileSprite(profileNumber - 1);
                }
            }
        }
        return null;
    }

    public Image GetProfileImageComponent(int index)
    {
        if (index >= 0 && index < profileImages.Length)
        {
            return profileImages[index];
        }
        return null;
    }

    public string GetCurrentActiveProfileId()
    {
        return currentActiveProfileId;
    }

    // Force refresh UI states
    public void RefreshUIStates()
    {
        CheckBinderStatusAndUpdateUI();
    }

    // Debug helper
    public void LogCurrentState()
    {
        Debug.Log("=== PROFILE IMAGE SELECTOR STATE ===");
        Debug.Log($"Contract Manager: {(contractManager != null ? "Connected" : "NULL")}");
        Debug.Log($"Has Binder: {(contractManager != null ? contractManager.HasVerifiedBinder().ToString() : "Unknown")}");
        Debug.Log($"Contract Manager hasActiveBinder: {(contractManager != null ? contractManager.hasActiveBinder.ToString() : "Unknown")}");
        Debug.Log($"Contract Manager currentBinderId: {(contractManager != null ? contractManager.currentBinderId : "Unknown")}");
        Debug.Log($"Is Processing: {isProcessing}");
        Debug.Log($"Pending Profile ID: {(string.IsNullOrEmpty(pendingProfileId) ? "None" : pendingProfileId)}");
        Debug.Log($"Current Active Profile ID: {(string.IsNullOrEmpty(currentActiveProfileId) ? "None" : currentActiveProfileId)}");

        Debug.Log("\nBinder Button States:");
        for (int i = 0; i < binderButtons.Length; i++)
        {
            if (binderButtons[i] != null)
            {
                Debug.Log($"  Button {i} ({binderButtons[i].name}): Interactable={binderButtons[i].interactable}");
            }
        }

        Debug.Log("\nProfile Image Sprite States:");
        for (int i = 0; i < profileImages.Length; i++)
        {
            if (profileImages[i] != null)
            {
                Debug.Log($"  Image {i} ({profileImages[i].name}): Active={profileImages[i].gameObject.activeSelf}");
            }
        }
        Debug.Log("====================================");
    }

    private void OpenExistingBinder(string binderId)
    {
        if (string.IsNullOrEmpty(binderId))
        {
            Debug.LogError("Cannot open binder - invalid binder ID");
            return;
        }

        string binderUrl = $"{contractManager.serverUrl}/binder/{binderId}";
        Debug.Log($"🌐 Opening existing binder at: {binderUrl}");

#if UNITY_WEBGL && !UNITY_EDITOR
    Application.ExternalEval($"window.open('{binderUrl}', '_blank')");
#else
        Application.OpenURL(binderUrl);
#endif
    }

}

// Request/Response classes for server communication
[System.Serializable]
public class UpdateProfileImageRequest
{
    public string walletAddress;
    public string profileImageId;
}

[System.Serializable]
public class UpdateProfileImageResponse
{
    public bool success;
    public string message;
    public string profileImageId;
    public string error;
}

[System.Serializable]
public class GetProfileImageResponse
{
    public bool success;
    public string profileImageId;
    public string error;
}