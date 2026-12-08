using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Security.Claims;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Authorization;
using Volo.Abp.Authorization;
using Volo.Abp.Authorization.Permissions;

namespace WellheadDynamics.WellStrap.Tenancy;

/// <summary>Permissions a test has taken away. Everything else is allowed.</summary>
public class TestPermissions
{
    public HashSet<string> Denied { get; } = new();

    public IDisposable Deny(params string[] permissions)
    {
        foreach (var permission in permissions)
        {
            Denied.Add(permission);
        }

        return new Restore(this, permissions);
    }

    private sealed class Restore : IDisposable
    {
        private readonly TestPermissions _owner;
        private readonly string[] _permissions;

        public Restore(TestPermissions owner, string[] permissions)
        {
            _owner = owner;
            _permissions = permissions;
        }

        public void Dispose()
        {
            foreach (var permission in _permissions)
            {
                _owner.Denied.Remove(permission);
            }
        }
    }
}

/// <summary>
/// Reads the [Authorize] attributes of the called method and its class, as ABP does,
/// and refuses the call when one of them names a permission the test has denied.
/// </summary>
public class TestMethodAuthorization : IMethodInvocationAuthorizationService
{
    private readonly TestPermissions _permissions;

    public TestMethodAuthorization(TestPermissions permissions)
    {
        _permissions = permissions;
    }

    public Task CheckAsync(MethodInvocationAuthorizationContext context)
    {
        var policies = context.Method.GetCustomAttributes<AuthorizeAttribute>(true)
            .Concat(context.Method.DeclaringType?.GetCustomAttributes<AuthorizeAttribute>(true) ?? [])
            .Select(x => x.Policy)
            .Where(x => x != null);

        foreach (var policy in policies)
        {
            if (_permissions.Denied.Contains(policy!))
            {
                throw new AbpAuthorizationException($"Permission {policy} is not granted.");
            }
        }

        return Task.CompletedTask;
    }
}

/// <summary>Answers permission questions asked in code from the same list of denied permissions.</summary>
public class TestPermissionChecker : IPermissionChecker
{
    private readonly TestPermissions _permissions;

    public TestPermissionChecker(TestPermissions permissions)
    {
        _permissions = permissions;
    }

    public Task<bool> IsGrantedAsync(string name) => Task.FromResult(!_permissions.Denied.Contains(name));

    public Task<bool> IsGrantedAsync(ClaimsPrincipal? claimsPrincipal, string name) => IsGrantedAsync(name);

    public Task<MultiplePermissionGrantResult> IsGrantedAsync(string[] names)
    {
        var result = new MultiplePermissionGrantResult();
        foreach (var name in names)
        {
            result.Result[name] = _permissions.Denied.Contains(name) ? PermissionGrantResult.Prohibited : PermissionGrantResult.Granted;
        }

        return Task.FromResult(result);
    }

    public Task<MultiplePermissionGrantResult> IsGrantedAsync(ClaimsPrincipal? claimsPrincipal, string[] names) => IsGrantedAsync(names);
}
