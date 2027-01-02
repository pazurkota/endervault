namespace endervault.Cloud;

/// <summary>A cloud drive operation failed. The message can be shown to the user.</summary>
public sealed class CloudDriveException(string message, Exception? innerException = null)
    : Exception(message, innerException);
