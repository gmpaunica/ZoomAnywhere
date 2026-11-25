namespace ZoomAnywhere.Core;

public static class RecoveryPolicy
{
    public static bool ShouldReset(bool owned,ZoomTransform recorded,ZoomTransform actual) =>
        owned && !recorded.IsIdentity && recorded.Matches(actual);
}
