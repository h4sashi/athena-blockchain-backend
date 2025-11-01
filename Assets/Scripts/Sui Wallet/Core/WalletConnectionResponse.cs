[System.Serializable]
public class WalletConnectionResponse
{
    public bool success;
    public string message;
    public ZKUserProfile profile;
    public bool needsUsernameSetup;
}