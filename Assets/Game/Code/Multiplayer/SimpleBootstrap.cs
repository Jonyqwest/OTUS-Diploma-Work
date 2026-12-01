using TMPro;
using UnityEngine;
using UnityEngine.UI;
using Zenject;

namespace Multiplayer
{
    public class SimpleBootstrap : MonoBehaviour
    {
        [Inject] private IMultiplayerFacade _facade;
        [SerializeField] private Button _startHost;
        [SerializeField] private Button _startClient;
        [SerializeField] private TMP_InputField _sessionCode;

        private void Start()
        {
            _startHost.onClick.AddListener(StartHost);
            _startClient.onClick.AddListener(StartClient);
        }

        private void StartHost() => _facade.StartHostAsync();

        private void StartClient() => _facade.StartClientAsync(_sessionCode.text);

        private void Update()
        {
            if(_sessionCode.text == string.Empty)
            {
                _sessionCode.text = _facade.SessionCode;
            }    
        }
    }
}