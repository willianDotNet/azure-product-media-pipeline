namespace MediaPipeline.Core.Domain;

/// <summary>
/// Processing lifecycle states for a product media asset.
/// </summary>
public enum MediaStatus
{
    Pending = 0,
    Processing = 1,
    Completed = 2,
    DeadLettered = 3
}
