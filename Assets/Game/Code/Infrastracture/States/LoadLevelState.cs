using Code.Infrastracture.Factory;
using Code.Infrastracture.Logic;
using Core.Character.Capsule;
using Core.Character.Controllers;
using UnityEngine;

namespace Code.Infrastracture.States
{
    public class LoadLevelState : IPayloadState<string>
    {
        private readonly GameStateMachine _stateMachine;
        private readonly SceneLoader _sceneLoader;
        private readonly LoadingCurtain _curtain;
        private readonly IGameFactory _gameFactory;

        public LoadLevelState(GameStateMachine stateMachine, SceneLoader sceneLoader, IGameFactory gameFactory, LoadingCurtain curtain)
        {
            _stateMachine = stateMachine;
            _sceneLoader = sceneLoader;
            _curtain = curtain;
            _gameFactory = gameFactory;
        }

        public void Enter(string scene)
        {
            _curtain.Show();
            _sceneLoader.Load(scene, OnLoaded);
        }

        private void OnLoaded()
        {
            // 1. Спавним героиню через фабрику
            GameObject hero = _gameFactory.CreateHero();

            // 2. Привязываем героиню к нашему CharacterCameraController
            BindHeroToController(hero);

            // 3. Запускаем игровой цикл
            _stateMachine.Enter<GameLoopState>();
        }

        private void BindHeroToController(GameObject hero)
        {
            if (hero == null) return;

            // Ищем ControllerFacade на сцене
            var controllerFacade = Object.FindAnyObjectByType<ControllerFacade>();
            if (controllerFacade != null)
            {
                var controllable = hero.GetComponentInChildren<IControllable>();
                if (controllable != null)
                {
                    controllerFacade.BindUnit(controllable);
                }
                else
                {
                    Debug.LogWarning("[LoadLevelState] У заспавненного героя не найден компонент IControllable!");
                }
            }
            else
            {
                Debug.LogWarning("[LoadLevelState] ControllerFacade не найден на загруженной сцене!");
            }
        }

        public void Exit() => _curtain.Hide();
    }
}