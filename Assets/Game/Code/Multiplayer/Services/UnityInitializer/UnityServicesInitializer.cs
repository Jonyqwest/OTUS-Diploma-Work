using Cysharp.Threading.Tasks;
using System;
using Unity.Services.Authentication;
using Unity.Services.Core;

namespace Multiplayer
{
    public class UnityServicesInitializer : IUnityServicesInitializer
    {
        private UniTask? _initializeTask;

        public bool IsReady()
        {
            if (UnityServices.State != ServicesInitializationState.Initialized)
                return false;

            return AuthenticationService.Instance.IsSignedIn;
        }

        public UniTask EnsureInitializedAsync()
        {
            if (IsReady())
            {
                return UniTask.CompletedTask;
            }

            _initializeTask ??= InitializeAsync().Preserve();

            return _initializeTask.Value;
        }

        private async UniTask InitializeAsync()
        {
            try
            {
                if (UnityServices.State != ServicesInitializationState.Initialized)
                {
                    var options = new InitializationOptions();
#if UNITY_EDITOR
                    options.SetProfile("editor_" + Guid.NewGuid().ToString("N").Substring(0, 8));
#endif
                    await UnityServices.InitializeAsync(options);
                }

                if (!AuthenticationService.Instance.IsSignedIn)
                    await AuthenticationService.Instance.SignInAnonymouslyAsync();
            }
            catch (Exception)
            {
                _initializeTask = null;
                throw;
            }
        }
    }
}