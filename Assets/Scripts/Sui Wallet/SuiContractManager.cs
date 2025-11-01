using UnityEngine;
using UnityEngine.Networking;
using System.Collections;
using System;

[System.Serializable]
public class CreateBinderRequest
{
    public string walletAddress;
    public string username;
    public string displayName;
}

[System.Serializable]
public class CreateBinderResponse
{
    public bool success;
    public string message;
    public string txBlock;
    public string binderId;   
    public bool alreadyExists;  
    public string error;
}

[System.Serializable]
public class BuyBoosterRequest
{
    public string walletAddress;
    public string binderId;
    public string boosterPackSerial;
    public string price;
    public string coinType;
}

[System.Serializable]
public class BuyBoosterResponse
{
    public bool success;
    public string message;
    public string txBlock;
    public string error;
}

[System.Serializable]
public class OpenBoosterRequest
{
    public string walletAddress;
    public string binderId;
    public string boosterPackSerial;
}

[System.Serializable]
public class OpenBoosterResponse
{
    public bool success;
    public string message;
    public string txBlock;
    public string error;
}

[System.Serializable]
public class UnopenedBooster
{
    public string booster_pack_serial;
    public string booster_pack_object_id;
    public string purchased_at;
    public string id;
}

[System.Serializable]
public class UnopenedBoostersResponse
{
    public bool success;
    public UnopenedBooster[] unopenedBoosters;
    public string error;
}

[System.Serializable]
public class VerifyTransactionRequest
{
    public string transactionHash;
    public string walletAddress;
}

[System.Serializable]
public class VerifyTransactionResponse
{
    public bool success;
    public bool verified;
    public string binderId;
    public string transactionHash;
    public string message;
    public string error;
}

[System.Serializable]
public class BinderStatusResponse
{
    public bool success;
    public bool hasBinder;
    public BinderInfo binderInfo;
    public bool needsVerification;
    public BlockchainBinder[] blockchainBinders;
    public string walletAddress;
    public string error;
}

[System.Serializable]
public class BinderInfo
{
    public string binderId;
    public bool verified;
    public string createdAt;
    public string transactionHash;
    public string status;
    public bool needsVerification;
}

[System.Serializable]
public class BlockchainBinder
{
    public string id;
    public bool verified;
    public bool onChain;
}

[System.Serializable]
public class SyncBindersResponse
{
    public bool success;
    public string message;
    public BlockchainBinderFull[] binders;
    public string error;
}

[System.Serializable]
public class BlockchainBinderFull
{
    public string id;
    public string type;
    // content object would go here but it's complex JSON
}


public class SuiContractManager : MonoBehaviour
{


    public static event Action<bool, string> OnBoosterRegistered;


    [Header("Server Configuration")]

    public string serverUrl = "https://rinoco.onrender.com";

    [Header("Contract Configuration")]
    [SerializeField] private string packageId = "0xedaabaec61e11a08cd95fcb3db1eb8226f7f0297cb2888a7c87eefefff6c0515";
    [SerializeField] private string boosterPackSerial = "origins_booster_pack";
    [SerializeField] private string boosterPrice = "500000000"; // 0.1 SUI in MIST
    [SerializeField] private string coinType = "0x2::sui::SUI";

    [Header("Current User State")]
    public string currentBinderId;
    public bool hasActiveBinder = false;

    [Header("Debug Configuration")]
    public bool enableDetailedLogging = true;

    [Header("Transaction Execution")]
    public string walletExecutionUrl = "https://sui-frontend-nu.vercel.app/execute";

    // Events for UI updates
    public static event Action<bool, string> OnBinderCreated;
public static event Action<bool, string> OnBoosterPurchased;
public static event Action<bool, string> OnBoosterOpened;
public static event Action<string> OnStatusUpdated;


    private DualAuthManager authManager;

    [Header("Binder Verification")]
    public float verificationRetryDelay = 5f;
    public int maxVerificationAttempts = 10;

    // Events for binder verification
    public static event System.Action<bool, string, string> OnBinderVerified; // success, binderId, message
    public static event System.Action<bool, BinderStatusResponse> OnBinderStatusChecked;
    public static event System.Action<string> OnTransactionSubmitted; // transactionHash


    private bool isVerifyingTransaction = false;
    private int verificationAttempts = 0;

    private string pendingTransactionHash;

    [Header("Real-time Verification")]
    public bool enableDatabasePolling = true;
    public float pollingInterval = 3f; // Check every 3 seconds
    public float pollingTimeout = 90f; // Poll for up to 90 seconds
    private bool isPollingForBinder = false;
    private Coroutine currentPollingCoroutine = null;

   public static event System.Action<bool, int, UnopenedBooster[]> OnBoosterInventoryUpdated;











    void Start()
    {
        authManager = DualAuthManager.Instance;
        if (authManager == null)
        {
            Debug.LogError("DualAuthManager instance not found! Make sure it's initialized before this script.");
        }

        // Check binder status when component starts if user is logged in
        if (IsUserLoggedIn())
        {
            StartCoroutine(DelayedBinderStatusCheck());
             StartCoroutine(DelayedBoosterPoll());
        }

        Debug.Log("Database polling enabled for real-time binder verification");
    }


    public void PollUnopenedBoosters()
    {
        string walletAddress = GetCurrentWalletAddress();
        if (string.IsNullOrEmpty(walletAddress))
        {
            Debug.LogWarning("Cannot poll boosters: no wallet address");
            return;
        }
        StartCoroutine(PollUnopenedBoostersCoroutine(walletAddress));
    }
private IEnumerator DelayedBoosterPoll()
{
    yield return new WaitForSeconds(1.5f); // Slight delay to ensure auth is fully settled
    PollUnopenedBoosters();
}


private IEnumerator PollUnopenedBoostersCoroutine(string walletAddress)
{
    using (UnityWebRequest req = UnityWebRequest.Get($"{serverUrl}/user-unopened-boosters/{walletAddress}"))
    {
        req.timeout = 10;
        yield return req.SendWebRequest();

        if (req.result == UnityWebRequest.Result.Success)
        {
            try
            {
                var response = JsonUtility.FromJson<UnopenedBoostersResponse>(req.downloadHandler.text);
                if (response.success)
                {
                    bool hasBoosters = response.unopenedBoosters != null && response.unopenedBoosters.Length > 0;
                    int boosterCount = hasBoosters ? response.unopenedBoosters.Length : 0;
                    
                    if (hasBoosters)
                    {
                        Debug.Log($"🎮 DEBUG: Player has {boosterCount} unopened booster(s):");
                        foreach (var booster in response.unopenedBoosters)
                        {
                            Debug.Log($"  - Serial: {booster.booster_pack_serial}, " +
                                      $"Object ID: {booster.booster_pack_object_id}, " +
                                      $"Purchased: {booster.purchased_at}");
                        }
                    }
                    else
                    {
                        Debug.Log("🎮 DEBUG: Player has no unopened boosters.");
                    }
                    
                    // Fire event for UI update
                    OnBoosterInventoryUpdated?.Invoke(hasBoosters, boosterCount, response.unopenedBoosters);
                }
                else
                {
                    Debug.LogWarning($"Failed to fetch unopened boosters: {response.error}");
                    OnBoosterInventoryUpdated?.Invoke(false, 0, null);
                }
            }
            catch (System.Exception e)
            {
                Debug.LogError($"Error parsing unopened boosters: {e.Message}");
                OnBoosterInventoryUpdated?.Invoke(false, 0, null);
            }
        }
        else
        {
            Debug.LogError($"Polling unopened boosters failed: {req.error}");
            OnBoosterInventoryUpdated?.Invoke(false, 0, null);
        }
    }
}



    public void BuyBooster()
    {
        if (!IsUserLoggedIn())
        {
            Debug.LogError("User must be logged in to buy booster");
            OnStatusUpdated?.Invoke("Please log in first");
            return;
        }

        if (string.IsNullOrEmpty(currentBinderId))
        {
            Debug.LogError("No active binder. Create a binder first.");
            OnStatusUpdated?.Invoke("Create a binder first");
            return;
        }

        // First check if booster pack exists
        Debug.Log("Checking booster pack availability before purchase...");
        StartCoroutine(CheckAndBuyBooster());
    }

 // Allow external scripts to trigger status updates safely
public void InvokeStatusUpdate(string message)
{
    OnStatusUpdated?.Invoke(message);
}

// Allow external scripts to trigger binder created event safely
public void InvokeBinderCreated(bool success, string message)
{
    OnBinderCreated?.Invoke(success, message);
}




    private IEnumerator CheckAndBuyBooster()
    {

        // Wait a moment for the check to complete
        yield return new WaitForSeconds(0.5f);

        // Proceed with purchase
        string walletAddress = GetCurrentWalletAddress();
        yield return StartCoroutine(BuyBoosterCoroutine(walletAddress));
    }



    public void StartManualPolling()
    {
        if (!IsUserLoggedIn())
        {
            Debug.LogError("User must be logged in to poll for binder");
            OnStatusUpdated?.Invoke("Please log in first");
            return;
        }

        if (isPollingForBinder)
        {
            Debug.Log("Polling already in progress");
            OnStatusUpdated?.Invoke("Already checking for binder...");
            return;
        }

        Debug.Log("Manual polling triggered");
        OnStatusUpdated?.Invoke("Manually checking for binder...");
        StartCoroutine(PollDatabaseForBinder());
    }

    public void StopPolling()
    {
        if (currentPollingCoroutine != null)
        {
            StopCoroutine(currentPollingCoroutine);
            currentPollingCoroutine = null;
        }

        isPollingForBinder = false;
        Debug.Log("Polling stopped");
        OnStatusUpdated?.Invoke("Polling stopped");
    }




    public void ExecuteTransactionInBrowser(string txBlock)
    {
        if (string.IsNullOrEmpty(txBlock))
        {
            Debug.LogError("No transaction block to execute");
            OnStatusUpdated?.Invoke("No transaction data to execute");
            return;
        }

        try
        {
            string executionUrl = $"{walletExecutionUrl}?tx={UnityWebRequest.EscapeURL(txBlock)}";

            if (enableDetailedLogging)
            {
                Debug.Log($"Transaction data length: {txBlock.Length}");
                Debug.Log($"Opening wallet execution page: {executionUrl}");
            }

            // Reset state
            pendingTransactionHash = "";
            isVerifyingTransaction = false;
            hasActiveBinder = false; // Reset to allow fresh polling

            OnStatusUpdated?.Invoke("Opening wallet to sign transaction...");
            Application.OpenURL(executionUrl);

            // Stop any existing polling
            if (currentPollingCoroutine != null)
            {
                StopCoroutine(currentPollingCoroutine);
            }

            // Start database polling
            if (enableDatabasePolling)
            {
                Debug.Log("🚀 Starting database polling for binder verification");
                currentPollingCoroutine = StartCoroutine(PollDatabaseForBinder());
            }
            else
            {
                Debug.LogWarning("Database polling is disabled - verification will not be automatic");
            }

        }
        catch (System.Exception e)
        {
            Debug.LogError($"Error opening transaction execution: {e.Message}");
            OnStatusUpdated?.Invoke("Error opening wallet interface");
        }
    }

    // Public method to manually trigger verification (for UI buttons)
    public void TriggerManualVerification()
    {
        if (!string.IsNullOrEmpty(pendingTransactionHash))
        {
            Debug.Log($"Manually triggering verification for: {pendingTransactionHash}");
            StartCoroutine(VerifyTransactionWithRetry(pendingTransactionHash));
        }
        else
        {
            Debug.Log("No pending transaction hash - trying binder sync instead");
            SyncUserBinders();
        }
    }

    private IEnumerator PollDatabaseForBinder()
    {
        if (isPollingForBinder)
        {
            Debug.Log("Polling already in progress, skipping...");
            yield break;
        }

        isPollingForBinder = true;
        float elapsed = 0f;
        string walletAddress = GetCurrentWalletAddress();

        if (string.IsNullOrEmpty(walletAddress))
        {
            Debug.LogError("No wallet address for polling");
            isPollingForBinder = false;
            yield break;
        }

        Debug.Log($"🔄 Started database polling for binder (checking every {pollingInterval}s)");
        OnStatusUpdated?.Invoke("Waiting for transaction confirmation...");

        int attemptCount = 0;

        while (elapsed < pollingTimeout && !hasActiveBinder)
        {
            attemptCount++;
            yield return new WaitForSeconds(pollingInterval);
            elapsed += pollingInterval;

            Debug.Log($"📊 Polling attempt #{attemptCount} ({elapsed:F1}s/{pollingTimeout}s)");
            OnStatusUpdated?.Invoke($"Checking for binder... ({elapsed:F0}s)");

            // Check binder status from database
            using (UnityWebRequest webRequest = UnityWebRequest.Get($"{serverUrl}/user-binder-status/{walletAddress}"))
            {
                webRequest.timeout = 10;
                yield return webRequest.SendWebRequest();

                if (webRequest.result == UnityWebRequest.Result.Success)
                {
                    try
                    {
                        BinderStatusResponse response = JsonUtility.FromJson<BinderStatusResponse>(webRequest.downloadHandler.text);

                        if (response.success && response.hasBinder && response.binderInfo != null)
                        {
                            if (response.binderInfo.verified)
                            {
                                // ✅ BINDER FOUND AND VERIFIED!
                                Debug.Log($"✅ BINDER VERIFIED! ID: {response.binderInfo.binderId}");

                                SetCurrentBinderId(response.binderInfo.binderId);
                                hasActiveBinder = true;

                                OnStatusUpdated?.Invoke("Binder created and verified successfully!");
                                OnBinderVerified?.Invoke(true, response.binderInfo.binderId, "Binder verified via database polling");

                                // Stop polling
                                isPollingForBinder = false;
                                yield break;
                            }
                            else
                            {
                                Debug.Log($"Binder found but not yet verified: {response.binderInfo.binderId}");
                            }
                        }
                        else
                        {
                            Debug.Log($"No binder found yet (attempt #{attemptCount})");
                        }
                    }
                    catch (System.Exception e)
                    {
                        Debug.LogError($"Error parsing polling response: {e.Message}");
                    }
                }
                else
                {
                    Debug.LogWarning($"Polling request failed: {webRequest.error}");
                }
            }

            // Also try syncing binders from blockchain every 15 seconds
            if (attemptCount % 5 == 0) // Every 5 attempts (15 seconds if interval is 3s)
            {
                Debug.Log("🔗 Attempting blockchain sync...");
                yield return StartCoroutine(SyncUserBindersCoroutine(walletAddress));

                // Check if sync found the binder
                if (hasActiveBinder)
                {
                    Debug.Log("✅ Binder found via blockchain sync!");
                    OnStatusUpdated?.Invoke("Binder synced from blockchain!");
                    OnBinderVerified?.Invoke(true, currentBinderId, "Binder synced from blockchain");
                    isPollingForBinder = false;
                    yield break;
                }
            }
        }

        // Timeout reached
        if (!hasActiveBinder)
        {
            Debug.Log("⏱️ Polling timeout - binder not found yet");
            OnStatusUpdated?.Invoke("Transaction may still be processing. Try 'Check Status' or 'Sync Binders'");
        }

        isPollingForBinder = false;
    }



    private IEnumerator DelayedBinderStatusCheck()
    {
        yield return new WaitForSeconds(1f); // Give other systems time to initialize
        CheckBinderStatus();
    }

    private IEnumerator MonitorTransactionCompletion()
    {

        // Use original monitoring logic
        float timeout = 300f;
        float elapsed = 0f;

        OnStatusUpdated?.Invoke("Waiting for transaction signature...");

        while (elapsed < timeout)
        {
            elapsed += Time.deltaTime;

            if (Application.isFocused && elapsed > 15f)
            {
                OnStatusUpdated?.Invoke("Checking for new binders...");
                SyncUserBinders();
                yield return new WaitForSeconds(3f);
                CheckBinderStatus();
                yield break;
            }

            yield return new WaitForSeconds(2f);
        }

        OnStatusUpdated?.Invoke("Transaction timeout - please check manually");

    }


    // Enhanced IsUserLoggedIn to also verify binder status
    public bool HasVerifiedBinder()
    {
        return hasActiveBinder && !string.IsNullOrEmpty(currentBinderId);
    }

    public bool IsUserLoggedIn()
    {
        return authManager != null && authManager.IsLoggedIn();
    }

    public string GetCurrentWalletAddress()
    {
        return authManager?.GetWalletAddress() ?? "";
    }

    public string GetCurrentUsername()
    {
        return authManager?.GetUsername() ?? "";
    }
    public void GetUserStatus()
    {
        Debug.Log("=== USER STATUS ===");
        Debug.Log($"Is Logged In: {IsUserLoggedIn()}");
        Debug.Log($"Wallet Address: {GetCurrentWalletAddress()}");
        Debug.Log($"Username: {GetCurrentUsername()}");
        Debug.Log($"Has Active Binder: {hasActiveBinder}");
        Debug.Log($"Current Binder ID: {currentBinderId}");
        Debug.Log($"Is Polling: {isPollingForBinder}");
        Debug.Log($"Polling Enabled: {enableDatabasePolling}");
        Debug.Log($"Auth Manager Available: {authManager != null}");

        if (IsUserLoggedIn())
        {
            CheckBinderStatus(); // Immediate status check
        }
    }
    public void CreateBinder()
    {
        if (!IsUserLoggedIn())
        {
            Debug.LogError("User must be logged in to create a binder");
            OnStatusUpdated?.Invoke("Please log in first");
            return;
        }

        string walletAddress = GetCurrentWalletAddress();
        string username = GetCurrentUsername();

        if (string.IsNullOrEmpty(walletAddress) || string.IsNullOrEmpty(username))
        {
            Debug.LogError("Invalid wallet address or username");
            OnStatusUpdated?.Invoke("Invalid wallet or username");
            return;
        }

        StartCoroutine(CreateBinderCoroutine(walletAddress, username, username));
    }

    public void CreateBinderWithDisplayName(string displayName)
    {
        if (!IsUserLoggedIn())
        {
            Debug.LogError("User must be logged in to create a binder");
            OnStatusUpdated?.Invoke("Please log in first");
            return;
        }

        string walletAddress = GetCurrentWalletAddress();
        string username = GetCurrentUsername();

        if (string.IsNullOrEmpty(walletAddress) || string.IsNullOrEmpty(username))
        {
            Debug.LogError("Invalid wallet address or username");
            OnStatusUpdated?.Invoke("Invalid wallet or username");
            return;
        }

        StartCoroutine(CreateBinderCoroutine(walletAddress, username, displayName));
    }

    public IEnumerator CreateBinderCoroutine(string walletAddress, string username, string displayName)
    {
        OnStatusUpdated?.Invoke("Creating binder transaction...");

        if (enableDetailedLogging)
        {
            Debug.Log($"=== BINDER CREATION DEBUG ===");
            Debug.Log($"Wallet Address: {walletAddress}");
            Debug.Log($"Username: {username}");
            Debug.Log($"Display Name: {displayName}");
            Debug.Log($"Server URL: {serverUrl}");
        }

        CreateBinderRequest request = new CreateBinderRequest
        {
            walletAddress = walletAddress,
            username = username,
            displayName = displayName
        };

        string json = JsonUtility.ToJson(request);
        Debug.Log($"Creating binder with request: {json}");

        using (UnityWebRequest webRequest = new UnityWebRequest($"{serverUrl}/create-binder", "POST"))
        {
            byte[] bodyRaw = System.Text.Encoding.UTF8.GetBytes(json);
            webRequest.uploadHandler = new UploadHandlerRaw(bodyRaw);
            webRequest.downloadHandler = new DownloadHandlerBuffer();
            webRequest.SetRequestHeader("Content-Type", "application/json");
            webRequest.timeout = 30;

            yield return webRequest.SendWebRequest();

            if (enableDetailedLogging)
            {
                Debug.Log($"Response Code: {webRequest.responseCode}");
                Debug.Log($"Response Text: {webRequest.downloadHandler.text}");
            }

            if (webRequest.result == UnityWebRequest.Result.Success)
            {
                try
                {
                    CreateBinderResponse response = JsonUtility.FromJson<CreateBinderResponse>(webRequest.downloadHandler.text);

                    if (response.success)
                    {
                        // ✅ NEW: Check if binder already exists
                        if (!string.IsNullOrEmpty(response.binderId) && string.IsNullOrEmpty(response.txBlock))
                        {
                            // Binder already exists - just update local state
                            Debug.Log($"✅ Binder already exists: {response.binderId}");

                            SetCurrentBinderId(response.binderId);
                            hasActiveBinder = true;

                            OnStatusUpdated?.Invoke("Binder already exists!");
                            OnBinderCreated?.Invoke(true, "Binder already verified");
                            OnBinderVerified?.Invoke(true, response.binderId, "Existing binder loaded");
                        }
                        else if (!string.IsNullOrEmpty(response.txBlock))
                        {
                            // New binder - execute transaction
                            Debug.Log("Binder creation transaction prepared successfully");
                            OnStatusUpdated?.Invoke("Transaction ready - opening wallet...");
                            OnBinderCreated?.Invoke(true, response.message);
                            ExecuteTransactionInBrowser(response.txBlock);
                        }
                        else
                        {
                            Debug.LogError("Invalid response - no transaction and no existing binder");
                            OnStatusUpdated?.Invoke("Invalid response from server");
                            OnBinderCreated?.Invoke(false, "Invalid server response");
                        }
                    }
                    else
                    {
                        string errorMsg = response.error ?? "Unknown error occurred";
                        Debug.LogError($"Binder creation failed: {errorMsg}");
                        OnStatusUpdated?.Invoke($"Failed: {errorMsg}");
                        OnBinderCreated?.Invoke(false, errorMsg);
                    }
                }
                catch (Exception e)
                {
                    Debug.LogError($"Error parsing binder creation response: {e.Message}");
                    Debug.LogError($"Raw response: {webRequest.downloadHandler.text}");
                    OnStatusUpdated?.Invoke("Error parsing response");
                    OnBinderCreated?.Invoke(false, "Response parsing error");
                }
            }
        }
    }
    
    // Manual transaction hash submission for verification
    public void SubmitTransactionHash(string transactionHash)
    {
        if (string.IsNullOrEmpty(transactionHash))
        {
            Debug.LogError("Transaction hash cannot be empty");
            return;
        }

        pendingTransactionHash = transactionHash;
        OnTransactionSubmitted?.Invoke(transactionHash);

        Debug.Log($"Transaction hash submitted: {transactionHash}");
        StartCoroutine(VerifyTransactionWithRetry(transactionHash));
    }

    private IEnumerator VerifyTransactionWithRetry(string transactionHash)
    {
        if (isVerifyingTransaction) yield break;

        isVerifyingTransaction = true;
        verificationAttempts = 0;

        string walletAddress = GetCurrentWalletAddress();
        if (string.IsNullOrEmpty(walletAddress))
        {
            OnStatusUpdated?.Invoke("No wallet address available for verification");
            isVerifyingTransaction = false;
            yield break;
        }

        while (verificationAttempts < maxVerificationAttempts && isVerifyingTransaction)
        {
            verificationAttempts++;
            OnStatusUpdated?.Invoke($"Verifying transaction... (Attempt {verificationAttempts}/{maxVerificationAttempts})");

            yield return StartCoroutine(VerifyTransactionCoroutine(transactionHash, walletAddress));

            // If verification was successful, break
            if (!isVerifyingTransaction) yield break;

            // Wait before retry
            yield return new WaitForSeconds(verificationRetryDelay);
        }

        if (verificationAttempts >= maxVerificationAttempts)
        {
            OnStatusUpdated?.Invoke("Transaction verification timed out - try checking binder status manually");
            OnBinderVerified?.Invoke(false, "", "Verification timeout");
        }

        isVerifyingTransaction = false;
    }

    private IEnumerator VerifyTransactionCoroutine(string transactionHash, string walletAddress)
    {
        VerifyTransactionRequest request = new VerifyTransactionRequest
        {
            transactionHash = transactionHash,
            walletAddress = walletAddress
        };

        string json = JsonUtility.ToJson(request);

        using (UnityWebRequest webRequest = new UnityWebRequest($"{serverUrl}/verify-transaction", "POST"))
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
                    VerifyTransactionResponse response = JsonUtility.FromJson<VerifyTransactionResponse>(webRequest.downloadHandler.text);

                    if (response.success && response.verified)
                    {
                        Debug.Log($"Transaction verified successfully! Binder ID: {response.binderId}");

                        // Update local state
                        SetCurrentBinderId(response.binderId);
                        hasActiveBinder = true;

                        OnStatusUpdated?.Invoke("Binder created and verified successfully!");
                        OnBinderVerified?.Invoke(true, response.binderId, response.message);

                        isVerifyingTransaction = false; // Stop verification loop
                    }
                    else
                    {
                        Debug.Log($"Transaction not yet verified: {response.message}");
                        OnStatusUpdated?.Invoke($"Verification pending: {response.message}");
                        // Continue verification loop
                    }
                }
                catch (System.Exception e)
                {
                    Debug.LogError($"Error parsing verification response: {e.Message}");
                    OnStatusUpdated?.Invoke("Error parsing verification response");
                }
            }
            else
            {
                Debug.LogError($"Verification request failed: {webRequest.error}");
                OnStatusUpdated?.Invoke("Verification request failed");
            }
        }
    }

    // Check user's binder status
    public void CheckBinderStatus()
    {
        string walletAddress = GetCurrentWalletAddress();
        if (string.IsNullOrEmpty(walletAddress))
        {
            Debug.LogError("No wallet address available");
            return;
        }

        StartCoroutine(CheckBinderStatusCoroutine(walletAddress));
    }

    private IEnumerator CheckBinderStatusCoroutine(string walletAddress)
    {
        OnStatusUpdated?.Invoke("Checking binder status...");

        using (UnityWebRequest webRequest = UnityWebRequest.Get($"{serverUrl}/user-binder-status/{walletAddress}"))
        {
            webRequest.timeout = 30;
            yield return webRequest.SendWebRequest();

            if (webRequest.result == UnityWebRequest.Result.Success)
            {
                try
                {
                    BinderStatusResponse response = JsonUtility.FromJson<BinderStatusResponse>(webRequest.downloadHandler.text);

                    if (response.success)
                    {
                        if (response.hasBinder && response.binderInfo != null && response.binderInfo.verified)
                        {
                            Debug.Log($"User has verified binder: {response.binderInfo.binderId}");

                            SetCurrentBinderId(response.binderInfo.binderId);
                            hasActiveBinder = true;

                            OnStatusUpdated?.Invoke("Binder found and verified!");
                        }
                        else if (response.needsVerification)
                        {
                            Debug.Log("User has pending binder transaction");
                            OnStatusUpdated?.Invoke("Binder transaction pending verification");
                        }
                        else
                        {
                            Debug.Log("User has no binder");
                            currentBinderId = "";
                            hasActiveBinder = false;
                            OnStatusUpdated?.Invoke("No binder found");
                        }

                        OnBinderStatusChecked?.Invoke(true, response);
                    }
                    else
                    {
                        Debug.LogError($"Binder status check failed: {response.error}");
                        OnStatusUpdated?.Invoke($"Status check failed: {response.error}");
                        OnBinderStatusChecked?.Invoke(false, response);
                    }
                }
                catch (System.Exception e)
                {
                    Debug.LogError($"Error parsing binder status response: {e.Message}");
                    OnStatusUpdated?.Invoke("Error checking binder status");
                    OnBinderStatusChecked?.Invoke(false, null);
                }
            }
            else
            {
                Debug.LogError($"Binder status request failed: {webRequest.error}");
                OnStatusUpdated?.Invoke("Failed to check binder status");
                OnBinderStatusChecked?.Invoke(false, null);
            }
        }
    }

    // Sync user's binders from blockchain
    public void SyncUserBinders()
    {
        string walletAddress = GetCurrentWalletAddress();
        if (string.IsNullOrEmpty(walletAddress))
        {
            Debug.LogError("No wallet address available for sync");
            return;
        }

        StartCoroutine(SyncUserBindersCoroutine(walletAddress));
    }

    private IEnumerator SyncUserBindersCoroutine(string walletAddress)
    {
        OnStatusUpdated?.Invoke("Syncing binders from blockchain...");

        var request = new { walletAddress = walletAddress };
        string json = JsonUtility.ToJson(request);

        using (UnityWebRequest webRequest = new UnityWebRequest($"{serverUrl}/sync-user-binders", "POST"))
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
                    SyncBindersResponse response = JsonUtility.FromJson<SyncBindersResponse>(webRequest.downloadHandler.text);

                    if (response.success)
                    {
                        if (response.binders != null && response.binders.Length > 0)
                        {
                            Debug.Log($"Synced {response.binders.Length} binder(s) from blockchain");

                            // Use first binder as active
                            SetCurrentBinderId(response.binders[0].id);
                            hasActiveBinder = true;

                            OnStatusUpdated?.Invoke($"Synced {response.binders.Length} binder(s) successfully!");
                        }
                        else
                        {
                            Debug.Log("No binders found on blockchain");
                            OnStatusUpdated?.Invoke("No binders found on blockchain");
                        }
                    }
                    else
                    {
                        Debug.LogError($"Binder sync failed: {response.error}");
                        OnStatusUpdated?.Invoke($"Sync failed: {response.error}");
                    }
                }
                catch (System.Exception e)
                {
                    Debug.LogError($"Error parsing sync response: {e.Message}");
                    OnStatusUpdated?.Invoke("Error parsing sync response");
                }
            }
            else
            {
                Debug.LogError($"Binder sync request failed: {webRequest.error}");
                OnStatusUpdated?.Invoke("Failed to sync binders");
            }
        }
    }

    // Public methods for UI
    public void ManualTransactionVerification(string transactionHash)
    {
        if (!string.IsNullOrEmpty(transactionHash))
        {
            SubmitTransactionHash(transactionHash);
        }
    }

    public void StopVerification()
    {
        isVerifyingTransaction = false;
        StopAllCoroutines();
        OnStatusUpdated?.Invoke("Verification stopped");
    }


    private IEnumerator PollTransactionStatus()
    {
        float timeout = 300f; // 5 minutes
        float elapsed = 0f;

        OnStatusUpdated?.Invoke("Waiting for transaction signature...");

        while (elapsed < timeout)
        {
            elapsed += Time.deltaTime;
            yield return new WaitForSeconds(2f);

            // Here you could implement actual polling logic:
            // 1. Poll your server for transaction completion
            // 2. Check blockchain for transaction status
            // 3. Listen for wallet callbacks
        }

        OnStatusUpdated?.Invoke("Transaction timeout - please check your wallet");
    }

  private IEnumerator BuyBoosterCoroutine(string walletAddress, string binderId = null, string packSerial = null, string price = null)
{
    OnStatusUpdated?.Invoke("Preparing booster purchase...");

    BuyBoosterRequest request = new BuyBoosterRequest
    {
        walletAddress = walletAddress,
        binderId = binderId ?? currentBinderId,
        boosterPackSerial = packSerial ?? boosterPackSerial,
        price = "500000000",
        coinType = coinType
    };

    string json = JsonUtility.ToJson(request);
    Debug.Log($"Buying booster with request: {json}");

    using (UnityWebRequest webRequest = new UnityWebRequest($"{serverUrl}/buy-booster", "POST"))
    {
        byte[] bodyRaw = System.Text.Encoding.UTF8.GetBytes(json);
        webRequest.uploadHandler = new UploadHandlerRaw(bodyRaw);
        webRequest.downloadHandler = new DownloadHandlerBuffer();
        webRequest.SetRequestHeader("Content-Type", "application/json");
        webRequest.timeout = 30;

        yield return webRequest.SendWebRequest();

        // ADD THIS: Log the response even on error
        Debug.Log($"Response Code: {webRequest.responseCode}");
        Debug.Log($"Response Body: {webRequest.downloadHandler.text}");

        if (webRequest.result == UnityWebRequest.Result.Success)
        {
            try
            {
                BuyBoosterResponse response = JsonUtility.FromJson<BuyBoosterResponse>(webRequest.downloadHandler.text);

                if (response.success && !string.IsNullOrEmpty(response.txBlock))
                {
                    Debug.Log("Booster purchase transaction prepared successfully");
                    OnStatusUpdated?.Invoke("Purchase ready - opening wallet...");
                    OnBoosterPurchased?.Invoke(true, response.message);
                    ExecuteTransactionInBrowser(response.txBlock);
                }
                else
                {
                    string errorMsg = response.error ?? "Unknown error occurred";
                    Debug.LogError($"Booster purchase failed: {errorMsg}");
                    OnStatusUpdated?.Invoke($"Failed: {errorMsg}");
                    OnBoosterPurchased?.Invoke(false, errorMsg);
                }
            }
            catch (Exception e)
            {
                Debug.LogError($"Error parsing booster purchase response: {e.Message}");
                OnStatusUpdated?.Invoke("Error parsing response");
                OnBoosterPurchased?.Invoke(false, "Response parsing error");
            }
        }
        else
        {
            // IMPROVED ERROR LOGGING
            string errorDetails = webRequest.downloadHandler.text;
            Debug.LogError($"Booster purchase request failed: {webRequest.error}");
            Debug.LogError($"Server response: {errorDetails}");
            OnStatusUpdated?.Invoke($"Request failed: {errorDetails}");
            OnBoosterPurchased?.Invoke(true, webRequest.error);
        }
    }
}

public void OpenBooster()
{
    if (!IsUserLoggedIn())
    {
        Debug.LogError("User must be logged in to open booster");
        OnStatusUpdated?.Invoke("Please log in first");
        return;
    }

    if (string.IsNullOrEmpty(currentBinderId))
    {
        Debug.LogError("No active binder. Create a binder first.");
        OnStatusUpdated?.Invoke("Create a binder first");
        return;
    }

    string walletAddress = GetCurrentWalletAddress();
    
    // Use default booster pack serial - server will find the actual object
    StartCoroutine(OpenBoosterCoroutine(walletAddress, currentBinderId, boosterPackSerial));
}




// Replace your OpenBoosterCoroutine in SuiContractManager.cs

private IEnumerator OpenBoosterCoroutine(string walletAddress, string binderId = null, string packSerial = null)
{
    OnStatusUpdated?.Invoke("Preparing to open booster...");

    OpenBoosterRequest request = new OpenBoosterRequest
    {
        walletAddress = walletAddress,
        binderId = binderId ?? currentBinderId,
        boosterPackSerial = packSerial ?? boosterPackSerial
    };

    string json = JsonUtility.ToJson(request);
    Debug.Log($"🎴 Opening booster with request: {json}");

    using (UnityWebRequest webRequest = new UnityWebRequest($"{serverUrl}/open-booster", "POST"))
    {
        byte[] bodyRaw = System.Text.Encoding.UTF8.GetBytes(json);
        webRequest.uploadHandler = new UploadHandlerRaw(bodyRaw);
        webRequest.downloadHandler = new DownloadHandlerBuffer();
        webRequest.SetRequestHeader("Content-Type", "application/json");
        webRequest.timeout = 30;

        yield return webRequest.SendWebRequest();

        // ✅ IMPROVED: Log full response for debugging
        Debug.Log($"📡 Open Booster Response Code: {webRequest.responseCode}");
        Debug.Log($"📡 Open Booster Response Body: {webRequest.downloadHandler.text}");

        if (webRequest.result == UnityWebRequest.Result.Success)
        {
            try
            {
                OpenBoosterResponse response = JsonUtility.FromJson<OpenBoosterResponse>(webRequest.downloadHandler.text);

                if (response.success && !string.IsNullOrEmpty(response.txBlock))
                {
                    Debug.Log("✅ Booster opening transaction prepared successfully");
                    OnStatusUpdated?.Invoke("Opening ready - opening wallet...");
                    OnBoosterOpened?.Invoke(true, response.message);
                    
                    // Execute the transaction
                    ExecuteTransactionInBrowser(response.txBlock);
                }
                else
                {
                    string errorMsg = response.error ?? "Unknown error occurred";
                    Debug.LogError($"❌ Booster opening failed: {errorMsg}");
                    OnStatusUpdated?.Invoke($"Failed: {errorMsg}");
                    OnBoosterOpened?.Invoke(false, errorMsg);
                }
            }
            catch (Exception e)
            {
                Debug.LogError($"❌ Error parsing booster opening response: {e.Message}");
                Debug.LogError($"Raw response: {webRequest.downloadHandler.text}");
                OnStatusUpdated?.Invoke("Error parsing response");
                OnBoosterOpened?.Invoke(false, "Response parsing error: " + e.Message);
            }
        }
        else
        {
            // ✅ IMPROVED: Show actual error from server
            string errorDetails = webRequest.downloadHandler.text;
            
            // Try to parse error as JSON
            string errorMessage = errorDetails;
            try
            {
                var errorObj = JsonUtility.FromJson<OpenBoosterResponse>(errorDetails);
                if (!string.IsNullOrEmpty(errorObj.error))
                {
                    errorMessage = errorObj.error;
                }
            }
            catch
            {
                // Not JSON, use raw error
                errorMessage = string.IsNullOrEmpty(errorDetails) ? webRequest.error : errorDetails;
            }

            Debug.LogError($"❌ Booster opening request failed: {webRequest.error}");
            Debug.LogError($"❌ Server response: {errorDetails}");
            Debug.LogError($"❌ Response code: {webRequest.responseCode}");
            
            OnStatusUpdated?.Invoke($"Request failed: {errorMessage}");
            OnBoosterOpened?.Invoke(false, errorMessage);
        }
    }
}






    // Utility methods
    public void SetCurrentBinderId(string binderId)
    {
        currentBinderId = binderId;
        hasActiveBinder = !string.IsNullOrEmpty(binderId);
        Debug.Log($"Set current binder ID: {binderId}");
    }

    public void SetBoosterPackSerial(string serial)
    {
        boosterPackSerial = serial;
        Debug.Log($"Set booster pack serial: {serial}");
    }

    public void SetBoosterPrice(string price)
    {
        boosterPrice = price;
        Debug.Log($"Set booster price: {price}");
    }

    public void TestBackendConnection()
    {
        StartCoroutine(TestBackendCoroutine());
    }

    private IEnumerator TestBackendCoroutine()
    {
        OnStatusUpdated?.Invoke("Testing backend connection...");

        using (UnityWebRequest webRequest = UnityWebRequest.Get($"{serverUrl}/ping"))
        {
            webRequest.timeout = 10;
            yield return webRequest.SendWebRequest();

            if (webRequest.result == UnityWebRequest.Result.Success)
            {
                Debug.Log($"Backend connection successful: {webRequest.downloadHandler.text}");
                OnStatusUpdated?.Invoke("Backend connection OK");
            }
            else
            {
                Debug.LogError($"Backend connection failed: {webRequest.error}");
                OnStatusUpdated?.Invoke($"Backend connection failed: {webRequest.error}");
            }
        }
    }

    public void CheckWalletStatus()
    {
        Debug.Log("=== WALLET STATUS CHECK ===");
        Debug.Log($"Is User Logged In: {IsUserLoggedIn()}");
        Debug.Log($"Wallet Address: {GetCurrentWalletAddress()}");
        Debug.Log($"Username: {GetCurrentUsername()}");
        Debug.Log($"Auth Manager Available: {authManager != null}");
        OnStatusUpdated?.Invoke("Wallet status logged to console");
    }
}