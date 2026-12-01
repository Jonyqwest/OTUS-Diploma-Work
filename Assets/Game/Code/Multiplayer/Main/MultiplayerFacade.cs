using Cysharp.Threading.Tasks;
using Unity.Services.Multiplayer;

namespace Multiplayer
{
    public class MultiplayerFacade : IMultiplayerFacade
    {
        public string SessionCode => _session?.Code;
        public bool IsInSession => _session != null;

        private IUnityServicesInitializer _unityServicesInitializer;
        private IMultiplayerService _multiplayerService;
        private ISession _session;

        public MultiplayerFacade(IUnityServicesInitializer unityServicesInitializer)
        {
            _unityServicesInitializer = unityServicesInitializer;
        }

        public async UniTask StartHostAsync()
        {
            if (IsInSession) return;

            await UniTask.WaitUntil(_unityServicesInitializer.IsReady);

            _multiplayerService ??= MultiplayerService.Instance;

            SessionOptions sessionOptions = CreateSessionOptions();

            _session = await _multiplayerService.CreateSessionAsync(sessionOptions);
            InitializeSession();
        }


        public async UniTask StartClientAsync(string sessionCode)
        {
            if (IsInSession) return;

            await UniTask.WaitUntil(_unityServicesInitializer.IsReady);

            _multiplayerService ??= MultiplayerService.Instance;

            _session = await _multiplayerService.JoinSessionByCodeAsync(sessionCode.Trim().ToUpperInvariant());
            InitializeSession();
        }

        public async UniTask LeaveAsync()
        {
            if (_session == null) return;

            await _session.LeaveAsync();

            ClearSession();
        }

        private void InitializeSession()
        {
            _session.Deleted += ClearSession;
            _session.RemovedFromSession += ClearSession;
        }

        private SessionOptions CreateSessionOptions()
        {
            SessionOptions sessionOptions = new SessionOptions().WithRelayNetwork();
            sessionOptions.MaxPlayers = KnownValues.Multiplayer.MaxPlayerCount;
            return sessionOptions;
        }

        private void ClearSession()
        {
            _session.Deleted -= ClearSession;
            _session.RemovedFromSession -= ClearSession;
            _session = null;
        }
    }
}