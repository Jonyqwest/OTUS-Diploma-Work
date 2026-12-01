using Cysharp.Threading.Tasks;
using System;
using System.Threading.Tasks;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using Zenject;

namespace Multiplayer
{
    public class SimpleBootstrap : MonoBehaviour
    {
        [Inject] private IMultiplayerFacade _facade;
        [Inject] private IUnityServicesInitializer _unityServicesInitializer;
        [Inject] private LoggerView _loggerView;
        [SerializeField] private Button _startHost;
        [SerializeField] private Button _startClient;
        [SerializeField] private TMP_InputField _sessionCode;

        private void Start()
        {
            EnableButtons(_unityServicesInitializer.IsReady());

            _startHost.onClick.AddListener(() => StartHost().Forget());
            _startClient.onClick.AddListener(() => StartClient().Forget());
            _unityServicesInitializer.OnInit += UnityInitialized;
        }

        private void Update()
        {
            if (_sessionCode.text == string.Empty)
            {
                _sessionCode.text = _facade.SessionCode;
            }

            _startClient.interactable = _sessionCode.text != string.Empty;
        }

        private async UniTask StartHost()
        {
            EnableButtons(false);
            _loggerView.SetMessage("Запуск сессии с хоста");

            try
            {
                await _facade.StartHostAsync();
            }
            catch(Exception e)
            {
                _loggerView.SetMessage(e.Message);
                return;
            }
        }

        private async UniTask StartClient()
        {
            EnableButtons(false);
            _loggerView.SetMessage("Подключение к сессии");

            try
            {
                await _facade.StartClientAsync(_sessionCode.text);
            }
            catch (Exception e)
            {
                _loggerView.SetMessage(e.Message);
                return;
            }
        }

        private void UnityInitialized()
        {
            _loggerView.SetMessage("Инициализация юнити сервисов завершена");
            EnableButtons(true);
        }

        private void EnableButtons(bool value)
        {
            _startHost.interactable = value;
            _startClient.interactable = value;
        }
    }
}