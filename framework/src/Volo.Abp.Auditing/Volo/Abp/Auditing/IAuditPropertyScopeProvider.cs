using System;

namespace Volo.Abp.Auditing;

/// <summary>
/// Controls which audit properties are automatically set in the current scope.
/// All audit properties are enabled by default.
/// Make and save the changes inside the scope, since the audit properties may be set while saving the changes.
/// </summary>
public interface IAuditPropertyScopeProvider
{
    /// <summary>
    /// Creates a scope in which the given audit properties are not automatically set.
    /// The other properties keep their current state.
    /// </summary>
    /// <returns>
    /// An <see cref="IDisposable"/> that restores the previous state when disposed.
    /// </returns>
    IDisposable Disable(AuditPropertyTypes properties = AuditPropertyTypes.All);

    /// <summary>
    /// Creates a scope in which the given audit properties are enabled.
    /// It can be used to re-enable properties inside a <see cref="Disable"/> scope.
    /// The other properties keep their current state.
    /// </summary>
    /// <returns>
    /// An <see cref="IDisposable"/> that restores the previous state when disposed.
    /// </returns>
    IDisposable Enable(AuditPropertyTypes properties = AuditPropertyTypes.All);

    /// <summary>
    /// Determines whether all the given audit properties are enabled in the current scope.
    /// </summary>
    bool IsEnabled(AuditPropertyTypes properties);
}
