using UnityEngine;
using UnityEngine.Networking;
using UnityEngine.UI;
using UnityEngine.SceneManagement;
using TMPro;
using System.Collections;

public class DualAuthManager : MonoBehaviour
{
    [Header("OAuth Configuration")]
    private string clientId = "854653782395-jraagjobnbr0q1m9hs09vh5d4kt8e9ea.apps.googleusercontent.com";
    private string redirectUri = "https://rinoco.onrender.com/auth/google/callback";

    [Header("Scene Configuration")]
    public string mainMenuSceneName = "MainMenu"; // Set this in inspector or code

    [Header("UI References - Main Menu")]
    public GameObject authSelectionPanel;
    public Button zkLoginButton;
    public Button browserWalletButton;
    public Button manualWalletButton;

    [Header("UI References - zkLogin")]
    public GameObject zkLoginPanel;
    public GameObject zkLoadingBar;
    public Button zkRetryButton;
    public Text zkStatusText;

    [Header("UI References - Browser Wallet")]
    public GameObject browserWalletPanel;
    public Button connectBrowserWalletButton;
    public Text browserWalletStatusText;
    public Text browserWalletInstructionText;

    [Header("UI References - Manual Wallet")]
    public GameObject manualWalletPanel;
    public InputField walletAddressInput;
    public Button connectWalletButton;
    public Button validateAddressButton;
    public Text walletStatusText;

    [Header("UI References - Username Setup")]
    public GameObject usernameSetupPanel;
    public InputField usernameInput;
    public Button confirmUsernameButton;
    public Button skipUsernameButton;
    public Text usernameStatusText;
    public Text usernamePromptText;

    [Header("UI References - User Profile")]
    public GameObject userProfilePanel;
    public Text userNameText;
    public Text userEmailText;
    public Text walletAddressText;
    public Text authMethodText;
    public Button logoutButton;
    public Button editUsernameButton;

    [Header("User Data")]
    public ZKUserProfile userProfile;

    // Static instance for DontDestroyOnLoad
    public static DualAuthManager Instance;

    private string state;
    private bool isPolling = false;
    private int pollAttempts = 0;
    private const int maxPollAttempts = 30;

    private void Awake()
    {
        // Implement singleton pattern with DontDestroyOnLoad
        if (Instance == null)
        {
            Instance = this;
            DontDestroyOnLoad(gameObject);
        }
        else
        {
            Destroy(gameObject);
            return;
        }
    }

    void Start()
    {
        SetupUI();
        ShowAuthSelection();
    }

    void SetupUI()
    {
        // Setup button listeners
        if (zkLoginButton != null) zkLoginButton.onClick.AddListener(StartZKLogin);
        if (browserWalletButton != null) browserWalletButton.onClick.AddListener(StartBrowserWalletAuth);
        if (manualWalletButton != null) manualWalletButton.onClick.AddListener(ShowManualWalletPanel);
        if (zkRetryButton != null) zkRetryButton.onClick.AddListener(StartZKLogin);

        // Browser wallet button
        if (connectBrowserWalletButton != null) connectBrowserWalletButton.onClick.AddListener(OpenWalletConnectPage);

        // Manual wallet buttons
        if (connectWalletButton != null) connectWalletButton.onClick.AddListener(ConnectManualWallet);
        if (validateAddressButton != null) validateAddressButton.onClick.AddListener(ValidateWalletAddress);

        // Username setup buttons
        if (confirmUsernameButton != null) confirmUsernameButton.onClick.AddListener(ConfirmUsername);
        if (skipUsernameButton != null) skipUsernameButton.onClick.AddListener(SkipUsername);

        // Profile buttons
        if (editUsernameButton != null) editUsernameButton.onClick.AddListener(ShowUsernameSetup);
        if (logoutButton != null) logoutButton.onClick.AddListener(Logout);

        // Setup input field validation
        if (walletAddressInput != null)
        {
            walletAddressInput.onValueChanged.AddListener(OnWalletAddressChanged);
        }

        if (usernameInput != null)
        {
            usernameInput.onValueChanged.AddListener(OnUsernameChanged);
        }

        // Initially disable buttons
        if (connectWalletButton != null) connectWalletButton.interactable = false;
    }


    

    void ShowAuthSelection()
    {
        Debug.Log("Showing authentication selection");
        ShowPanel(authSelectionPanel);
        UpdateStatus("Choose your authentication method", zkStatusText);
        UpdateStatus("Choose your authentication method", browserWalletStatusText);
        UpdateStatus("Choose your authentication method", walletStatusText);
    }

    void ShowPanel(GameObject panel)
    {
        Debug.Log($"Showing panel: {panel?.name}");
        
        // Hide all panels
        SetPanelActive(authSelectionPanel, false);
        SetPanelActive(zkLoginPanel, false);
        SetPanelActive(browserWalletPanel, false);
        SetPanelActive(manualWalletPanel, false);
        SetPanelActive(usernameSetupPanel, false);
        SetPanelActive(userProfilePanel, false);

        // Show target panel
        SetPanelActive(panel, true);
    }

    void SetPanelActive(GameObject panel, bool active)
    {
        if (panel != null) panel.SetActive(active);
    }

    // zkLogin Authentication Methods
    public void StartZKLogin()
    {
        Debug.Log("Starting zkLogin authentication");
        ShowPanel(zkLoginPanel);
        LoginWithGoogleZK();
    }

    void LoginWithGoogleZK()
    {
        if (isPolling)
        {
            Debug.LogWarning("Already polling for authentication. Please wait.");
            return;
        }

        state = System.Guid.NewGuid().ToString();
        string authUrl = $"https://accounts.google.com/o/oauth2/v2/auth?" +
                        $"client_id={clientId}" +
                        $"&redirect_uri={redirectUri}" +
                        $"&response_type=code" +
                        $"&scope=email%20profile" +
                        $"&access_type=offline" +
                        $"&state={state}";

        Debug.Log($"Opening zkLogin URL: {authUrl}");
        UpdateStatus("Opening Google Sign-In...", zkStatusText);

        pollAttempts = 0;
        SetPanelActive(zkLoadingBar, true);
        if (zkRetryButton != null) zkRetryButton.gameObject.SetActive(false);

        Application.OpenURL(authUrl);
        StartCoroutine(PollForUserProfile());
    }

    // Browser Wallet Authentication Methods
    public void StartBrowserWalletAuth()
    {
        Debug.Log("Starting browser wallet authentication");
        ShowPanel(browserWalletPanel);

        if (browserWalletInstructionText != null)
        {
            browserWalletInstructionText.text = "Click 'Connect Wallet' to open the wallet connection page in your browser.\n\n" +
                                              "Make sure you have a Sui wallet extension installed (Sui Wallet, Suiet, or Ethos).";
        }

        UpdateStatus("Ready to connect browser wallet", browserWalletStatusText);
    }

    public void OpenWalletConnectPage()
    {
        if (isPolling)
        {
            Debug.LogWarning("Already polling for authentication. Please wait.");
            return;
        }

        state = System.Guid.NewGuid().ToString();
        string walletConnectUrl = $"https://rinoco.onrender.com/wallet-connect?state={state}";

        Debug.Log($"Opening wallet connect page: {walletConnectUrl}");
        UpdateStatus("Opening wallet connection page...", browserWalletStatusText);

        pollAttempts = 0;
        isPolling = true;

        Application.OpenURL(walletConnectUrl);
        StartCoroutine(PollForUserProfile());
    }

    IEnumerator PollForUserProfile()
    {
        isPolling = true;
        string profileEndpoint = $"https://rinoco.onrender.com/getProfile?state={state}";

        while (pollAttempts < maxPollAttempts)
        {
            pollAttempts++;

            using (UnityWebRequest request = UnityWebRequest.Get(profileEndpoint))
            {
                request.timeout = 10;
                yield return request.SendWebRequest();

                if (request.result == UnityWebRequest.Result.Success)
                {
                    try
                    {
                        userProfile = JsonUtility.FromJson<ZKUserProfile>(request.downloadHandler.text);

                        if (userProfile != null && !string.IsNullOrEmpty(userProfile.suiWallet))
                        {
                            // Determine if this came from browser wallet or zkLogin
                            string authType = userProfile.authMethod == "browser_wallet" ? "browser_wallet" : "zklogin";
                            OnAuthenticationSuccess(authType);
                            yield break;
                        }
                    }
                    catch (System.Exception e)
                    {
                        Debug.LogError($"JSON parsing error: {e.Message}");
                        OnAuthenticationFailed("Failed to parse authentication response");
                        yield break;
                    }
                }
                else if (request.responseCode == 404)
                {
                    // Update appropriate status text based on current panel
                    if (zkLoginPanel != null && zkLoginPanel.activeInHierarchy)
                    {
                        UpdateStatus($"Waiting for Google sign-in... ({pollAttempts}/{maxPollAttempts})", zkStatusText);
                    }
                    else if (browserWalletPanel != null && browserWalletPanel.activeInHierarchy)
                    {
                        UpdateStatus($"Waiting for wallet connection... ({pollAttempts}/{maxPollAttempts})", browserWalletStatusText);
                    }
                }
                else
                {
                    if (pollAttempts >= 5)
                    {
                        OnAuthenticationFailed($"Server error: {request.responseCode}");
                        yield break;
                    }
                }
            }

            yield return new WaitForSeconds(2f);
        }

        OnAuthenticationFailed("Authentication timeout. Please try again.");
    }

    void OnAuthenticationFailed(string errorMessage)
    {
        isPolling = false;
        Debug.LogError($"Authentication failed: {errorMessage}");

        // Update status based on active panel
        if (zkLoginPanel != null && zkLoginPanel.activeInHierarchy)
        {
            UpdateStatus($"Sign-in failed: {errorMessage}", zkStatusText);
            SetPanelActive(zkLoadingBar, false);
            if (zkRetryButton != null) zkRetryButton.gameObject.SetActive(true);
        }
        else if (browserWalletPanel != null && browserWalletPanel.activeInHierarchy)
        {
            UpdateStatus($"Wallet connection failed: {errorMessage}", browserWalletStatusText);
        }
    }

    // Manual Wallet Authentication Methods
    void ShowManualWalletPanel()
    {
        Debug.Log("Showing manual wallet panel");
        ShowPanel(manualWalletPanel);
        UpdateStatus("Enter your Sui wallet address", walletStatusText);

        if (walletAddressInput != null) walletAddressInput.text = "";
        if (connectWalletButton != null) connectWalletButton.interactable = false;
    }

    void OnWalletAddressChanged(string address)
    {
        if (connectWalletButton != null) connectWalletButton.interactable = false;

        if (string.IsNullOrEmpty(address))
        {
            UpdateStatus("Enter your Sui wallet address", walletStatusText);
        }
        else if (address.Length < 10)
        {
            UpdateStatus("Wallet address too short", walletStatusText);
        }
        else
        {
            UpdateStatus("Click 'Validate' to check address", walletStatusText);
        }
    }

    public void ValidateWalletAddress()
    {
        string address = walletAddressInput?.text?.Trim();
        if (string.IsNullOrEmpty(address))
        {
            UpdateStatus("Please enter a wallet address", walletStatusText);
            return;
        }

        StartCoroutine(ValidateAddressCoroutine(address));
    }

    IEnumerator ValidateAddressCoroutine(string address)
    {
        Debug.Log($"Validating wallet address: {address}");
        UpdateStatus("Validating wallet address...", walletStatusText);

        WalletValidationRequest request = new WalletValidationRequest { address = address };
        string json = JsonUtility.ToJson(request);

        using (UnityWebRequest webRequest = new UnityWebRequest("https://rinoco.onrender.com/validate-wallet", "POST"))
        {
            byte[] bodyRaw = System.Text.Encoding.UTF8.GetBytes(json);
            webRequest.uploadHandler = new UploadHandlerRaw(bodyRaw);
            webRequest.downloadHandler = new DownloadHandlerBuffer();
            webRequest.SetRequestHeader("Content-Type", "application/json");
            webRequest.timeout = 30;

            yield return webRequest.SendWebRequest();

            if (webRequest.result == UnityWebRequest.Result.Success)
            {
                try
                {
                    WalletValidationResponse response = JsonUtility.FromJson<WalletValidationResponse>(webRequest.downloadHandler.text);

                    if (response.valid)
                    {
                        Debug.Log("Wallet address validation successful");
                        UpdateStatus("Valid wallet address - Ready to connect!", walletStatusText);
                        if (connectWalletButton != null) connectWalletButton.interactable = true;
                    }
                    else
                    {
                        Debug.Log($"Wallet address validation failed: {response.message}");
                        UpdateStatus($"Invalid: {response.message}", walletStatusText);
                        if (connectWalletButton != null) connectWalletButton.interactable = false;
                    }
                }
                catch (System.Exception e)
                {
                    UpdateStatus("Validation error occurred", walletStatusText);
                    Debug.LogError($"Validation error: {e.Message}");
                    if (connectWalletButton != null) connectWalletButton.interactable = false;
                }
            }
            else
            {
                UpdateStatus("Failed to validate address", walletStatusText);
                Debug.LogError($"Validation failed: {webRequest.error}");
                if (connectWalletButton != null) connectWalletButton.interactable = false;
            }
        }
    }

    public void ConnectManualWallet()
    {
        string walletAddress = walletAddressInput?.text?.Trim();

        if (string.IsNullOrEmpty(walletAddress))
        {
            UpdateStatus("Please enter a wallet address", walletStatusText);
            return;
        }

        Debug.Log($"Connecting manual wallet: {walletAddress}");
        StartCoroutine(ConnectWalletCoroutine(walletAddress));
    }

    IEnumerator ConnectWalletCoroutine(string walletAddress)
    {
        UpdateStatus("Connecting wallet...", walletStatusText);

        WalletConnectionRequest request = new WalletConnectionRequest
        {
            walletAddress = walletAddress,
            state = System.Guid.NewGuid().ToString()
        };

        string json = JsonUtility.ToJson(request);

        using (UnityWebRequest webRequest = new UnityWebRequest("https://rinoco.onrender.com/auth/wallet", "POST"))
        {
            byte[] bodyRaw = System.Text.Encoding.UTF8.GetBytes(json);
            webRequest.uploadHandler = new UploadHandlerRaw(bodyRaw);
            webRequest.downloadHandler = new DownloadHandlerBuffer();
            webRequest.SetRequestHeader("Content-Type", "application/json");
            webRequest.timeout = 30;

            yield return webRequest.SendWebRequest();

            if (webRequest.result == UnityWebRequest.Result.Success)
            {
                try
                {
                    WalletConnectionResponse response = JsonUtility.FromJson<WalletConnectionResponse>(webRequest.downloadHandler.text);

                    if (response.success)
                    {
                        userProfile = response.profile;
                        userProfile.needsUsernameSetup = response.needsUsernameSetup;

                        if (response.needsUsernameSetup)
                        {
                            Debug.Log("Manual wallet connected - Username setup required");
                            ShowUsernameSetup();
                        }
                        else
                        {
                            Debug.Log("Manual wallet connected successfully");
                            OnAuthenticationSuccess("manual_wallet");
                        }
                    }
                    else
                    {
                        Debug.Log($"Manual wallet connection failed: {response.message}");
                        UpdateStatus($"Connection failed: {response.message}", walletStatusText);
                    }
                }
                catch (System.Exception e)
                {
                    UpdateStatus("Connection error occurred", walletStatusText);
                    Debug.LogError($"Connection error: {e.Message}");
                }
            }
            else
            {
                UpdateStatus($"Connection failed: {webRequest.error}", walletStatusText);
                Debug.LogError($"Connection failed: {webRequest.error}");
            }
        }
    }

    // Username Setup Methods
    void ShowUsernameSetup()
    {
        Debug.Log("Showing username setup");
        ShowPanel(usernameSetupPanel);

        if (usernamePromptText != null)
        {
            bool isNewUser = userProfile != null && (string.IsNullOrEmpty(userProfile.name) || userProfile.name.StartsWith("Player_"));
            usernamePromptText.text = isNewUser ?
                "Welcome! Choose a username for your account:" :
                $"Update your username (currently: {userProfile?.name}):";
        }

        if (usernameInput != null)
        {
            usernameInput.text = "";
            usernameInput.placeholder.GetComponent<Text>().text = "Enter username...";
        }

        UpdateStatus("Choose a unique username", usernameStatusText);

        if (confirmUsernameButton != null) confirmUsernameButton.interactable = false;
    }

    void OnUsernameChanged(string username)
    {
        if (confirmUsernameButton == null) return;

        username = username.Trim();

        if (string.IsNullOrEmpty(username))
        {
            confirmUsernameButton.interactable = false;
            UpdateStatus("Enter a username", usernameStatusText);
        }
        else if (username.Length < 3)
        {
            confirmUsernameButton.interactable = false;
            UpdateStatus("Username must be at least 3 characters", usernameStatusText);
        }
        else if (username.Length > 20)
        {
            confirmUsernameButton.interactable = false;
            UpdateStatus("Username must be less than 20 characters", usernameStatusText);
        }
        else if (!System.Text.RegularExpressions.Regex.IsMatch(username, @"^[a-zA-Z0-9_-]+$"))
        {
            confirmUsernameButton.interactable = false;
            UpdateStatus("Username can only contain letters, numbers, _ and -", usernameStatusText);
        }
        else
        {
            confirmUsernameButton.interactable = true;
            UpdateStatus("Username looks good!", usernameStatusText);
        }
    }

    public void ConfirmUsername()
    {
        string username = usernameInput?.text?.Trim();
        if (string.IsNullOrEmpty(username) || userProfile == null)
        {
            UpdateStatus("Please enter a valid username", usernameStatusText);
            return;
        }

        Debug.Log($"Confirming username: {username}");
        StartCoroutine(SetupUsernameCoroutine(username));
    }

    IEnumerator SetupUsernameCoroutine(string username)
    {
        UpdateStatus("Setting up username...", usernameStatusText);
        if (confirmUsernameButton != null) confirmUsernameButton.interactable = false;

        UsernameSetupRequest request = new UsernameSetupRequest
        {
            walletAddress = userProfile.suiWallet,
            username = username
        };

        string json = JsonUtility.ToJson(request);

        using (UnityWebRequest webRequest = new UnityWebRequest("https://rinoco.onrender.com/setup-username", "POST"))
        {
            byte[] bodyRaw = System.Text.Encoding.UTF8.GetBytes(json);
            webRequest.uploadHandler = new UploadHandlerRaw(bodyRaw);
            webRequest.downloadHandler = new DownloadHandlerBuffer();
            webRequest.SetRequestHeader("Content-Type", "application/json");
            webRequest.timeout = 30;

            yield return webRequest.SendWebRequest();

            if (webRequest.result == UnityWebRequest.Result.Success)
            {
                try
                {
                    UsernameSetupResponse response = JsonUtility.FromJson<UsernameSetupResponse>(webRequest.downloadHandler.text);

                    if (response.success)
                    {
                        Debug.Log($"Username setup successful: {username}");
                        userProfile = response.profile;
                        userProfile.needsUsernameSetup = false;
                        OnAuthenticationSuccess(userProfile.authMethod);
                    }
                    else
                    {
                        Debug.Log($"Username setup failed: {response.message}");
                        UpdateStatus($"Username setup failed: {response.message}", usernameStatusText);
                        if (confirmUsernameButton != null) confirmUsernameButton.interactable = true;
                    }
                }
                catch (System.Exception e)
                {
                    UpdateStatus("Username setup error occurred", usernameStatusText);
                    Debug.LogError($"Username setup error: {e.Message}");
                    if (confirmUsernameButton != null) confirmUsernameButton.interactable = true;
                }
            }
            else
            {
                UpdateStatus("Failed to setup username", usernameStatusText);
                Debug.LogError($"Username setup failed: {webRequest.error}");
                if (confirmUsernameButton != null) confirmUsernameButton.interactable = true;
            }
        }
    }

    public void SkipUsername()
    {
        Debug.Log("Username setup skipped");
        if (userProfile != null)
        {
            userProfile.needsUsernameSetup = false;
            OnAuthenticationSuccess(userProfile.authMethod);
        }
    }

    // Public method to update username from other scripts (like SceneController)
    public void UpdateUsername(string newUsername)
    {
        if (userProfile == null)
        {
            Debug.LogError("No user profile found. User must be logged in to update username.");
            return;
        }

        if (string.IsNullOrEmpty(newUsername?.Trim()))
        {
            Debug.LogError("Username cannot be empty");
            return;
        }

        StartCoroutine(UpdateUsernameCoroutine(newUsername.Trim()));
    }

    // Coroutine specifically for updating username from other scenes
    private IEnumerator UpdateUsernameCoroutine(string username)
    {
        Debug.Log($"Updating username to: {username}");

        UsernameSetupRequest request = new UsernameSetupRequest
        {
            walletAddress = userProfile.suiWallet,
            username = username
        };

        string json = JsonUtility.ToJson(request);

        using (UnityWebRequest webRequest = new UnityWebRequest("https://rinoco.onrender.com/setup-username", "POST"))
        {
            byte[] bodyRaw = System.Text.Encoding.UTF8.GetBytes(json);
            webRequest.uploadHandler = new UploadHandlerRaw(bodyRaw);
            webRequest.downloadHandler = new DownloadHandlerBuffer();
            webRequest.SetRequestHeader("Content-Type", "application/json");
            webRequest.timeout = 30;

            yield return webRequest.SendWebRequest();

            if (webRequest.result == UnityWebRequest.Result.Success)
            {
                try
                {
                    UsernameSetupResponse response = JsonUtility.FromJson<UsernameSetupResponse>(webRequest.downloadHandler.text);

                    if (response.success)
                    {
                        Debug.Log($"Username update successful: {username}");
                        userProfile = response.profile;
                        
                        // Update the username display in the current scene
                        // UpdateMainMenuUsername();
                        
                        // Notify that username was updated successfully
                        OnUsernameUpdated(true, "Username updated successfully!");
                    }
                    else
                    {
                        Debug.LogError($"Username update failed: {response.message}");
                        OnUsernameUpdated(false, response.message);
                    }
                }
                catch (System.Exception e)
                {
                    Debug.LogError($"Username update error: {e.Message}");
                    OnUsernameUpdated(false, "Username update error occurred");
                }
            }
            else
            {
                Debug.LogError($"Username update failed: {webRequest.error}");
                OnUsernameUpdated(false, "Failed to update username");
            }
        }
    }

    // Event system for username update callbacks
    public System.Action<bool, string> OnUsernameUpdateComplete;

    private void OnUsernameUpdated(bool success, string message)
    {
        Debug.Log($"Username update result: {success} - {message}");
        OnUsernameUpdateComplete?.Invoke(success, message);
    }

    // Shared Success Handler - Now loads Main Menu scene
    void OnAuthenticationSuccess(string method)
    {
        isPolling = false;

        Debug.Log($"Authentication successful via {method}!");
        Debug.Log($"   Name: {userProfile.name}");
        Debug.Log($"   Sui Wallet: {userProfile.suiWallet}");
        Debug.Log($"   Auth Method: {userProfile.authMethod}");
        Debug.Log($"   Wallet Name: {userProfile.walletName}");
        Debug.Log($"   Signature Verified: {userProfile.signatureVerified}");

        // Load the main menu scene
        LoadMainMenuScene();
    }

    private void LoadMainMenuScene()
    {
        Debug.Log($"Loading main menu scene: {mainMenuSceneName}");
        
        if (string.IsNullOrEmpty(mainMenuSceneName))
        {
            Debug.LogError("Main menu scene name is not set! Please set it in the inspector.");
            return;
        }

        SceneManager.LoadScene(mainMenuSceneName);
    }

    void ShowUserProfile()
    {
        Debug.Log("Showing user profile panel");
        ShowPanel(userProfilePanel);

        if (userNameText != null) userNameText.text = $"Welcome, {userProfile.name}!";
        if (userEmailText != null)
        {
            userEmailText.text = string.IsNullOrEmpty(userProfile.email) ? "No email linked" : userProfile.email;
        }
        if (walletAddressText != null) walletAddressText.text = $"Wallet: {userProfile.suiWallet}";
        if (authMethodText != null)
        {
            string methodDisplay = userProfile.authMethod switch
            {
                "zklogin" => "zkLogin (Google)",
                "browser_wallet" => $"Browser Wallet ({userProfile.walletName})",
                "manual_wallet" => "Manual Wallet",
                _ => userProfile.authMethod
            };
            authMethodText.text = methodDisplay;
        }

        // Show edit username button for appropriate users
        if (editUsernameButton != null)
        {
            bool canEditUsername = userProfile.authMethod != "zklogin" || userProfile.name.StartsWith("Player_");
            editUsernameButton.gameObject.SetActive(canEditUsername);
        }
    }

    // Utility Methods
    void UpdateStatus(string message, Text statusText)
    {
        if (statusText != null) statusText.text = message;
        Debug.Log($"Status: {message}");
    }

    public void Logout()
    {
        Debug.Log("User logging out");
        userProfile = null;
        ShowAuthSelection();
    }

    public bool IsLoggedIn()
    {
        return userProfile != null && !string.IsNullOrEmpty(userProfile.suiWallet);
    }

    public string GetWalletAddress()
    {
        return userProfile?.suiWallet ?? "";
        Debug.Log($"{userProfile?.suiWallet}");    
    }

    public string GetAuthMethod()
    {
        return userProfile?.authMethod ?? "";
    }

    public string GetUsername()
    {
        return userProfile?.name ?? "";
    }

    public string GetWalletName()
    {
        return userProfile?.walletName ?? "";
    }

    public bool IsSignatureVerified()
    {
        return userProfile?.signatureVerified ?? false;
    }

    // Public method to get user profile data
    public ZKUserProfile GetUserProfile()
    {
        return userProfile;
    }

    void OnDestroy()
    {
        isPolling = false;
      
    }
}