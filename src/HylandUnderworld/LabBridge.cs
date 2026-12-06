namespace HylandUnderworld
{
    /// <summary>Story rewards apply the flag and the registered recipe/shop availability together.</summary>
    internal static class LabBridge
    {
        internal static void Unlock(string drug)
        {
            LabContent.Unlock(drug);
        }
    }
}
