using System;
using BallControler;
using Core.Character.Controllers;
using Core.Input.Interfaces;
using UnityEngine;

namespace Core.Character.Capsule
{
    /// <summary>
    /// Внешний юнит (пустой GameObject) → контроллер.
    /// Спавнит невидимую физическую сферу (PhysicsDriver.prefab) как своего ребёнка,
    /// связывает её с капсулой (сенсоры, конфиг). Синхронизацию капсулы за сферой
    /// делает fallowTheBall на самой капсуле.
    /// </summary>
    public class AvatarConstructor 
    {
        
        public AvatarConstructor(AvatarFacade avatarFacade)
        {
            _avatarFacade =  avatarFacade;
            
            //Получили префаб
            var path = avatarFacade.DriverPrefabPath;
            driverPrefab = Resources.Load<GameObject>(path);
            //получаем родителя (попытка обернуть аватар и драйвер)
            _perentColliderContainer = avatarFacade.transform.parent;
            //Получили модель
            //_model = avatarFacade.Model3D;
            //Получение Юнита
            _owner = avatarFacade.transform;
            
            //------создаем драйвер--------//
            
            CreateDriver();
            
             
            //Получили CameraTarget из драйвера
            // CameraTarget = _ballDriver.GetComponent<RigBall>().BallHead;
            
           
            
            
            //avatarFacade.SetDriverAndCameraTarget(_driver, CameraTarget);//под вопросом (вернули цель и драйвер в фасад)
            
            //avatarFacade.InitModelRotate(_rigBall.BallCapsul);//под вопросом (вернули капсулу)
        }

        
        private GameObject driverPrefab;

        private Transform ColliderContainer;
        private Transform _model;

        public Transform frontSensor;
        public Transform leftSensor;
        public Transform rightSensor;

        public BallCharacterConfig config;

        public Transform FootPosition => _rigBall?.BallFoot ?? null;

        public Transform CameraTarget => _rigBall?.BallHead;
        // public Transform CameraTarget => _avatarFacade.transform;
        //public Transform CameraTarget => ResolveHeadAnchor();
       
        private GameObject _ballDriver;
        private RigBall _rigBall;
        private BallCharacterController _driver;

        public GameObject BallDriver => _ballDriver;
        public RigBall RigBall => _rigBall;
        public IPossessable Driver => _driver;
        private Transform _perentColliderContainer;

        private Transform _owner;
        private AvatarFacade _avatarFacade;


        private Transform ResolveHeadAnchor()
        {
            Transform root = _model != null ? _model : _owner;
            if (root == null) return null;

            foreach (var t in root.GetComponentsInChildren<Transform>(true))
            {
                if (t.name == "HeadAnchor")
                    return t;
            }
            return root;
        }

        public BallCharacterController CreateDriver()
        {
            if (_driver != null) return _driver; //если драйвер уже есть
            
            if (driverPrefab == null)
            {
                Debug.LogError("[UnitFasade] spherePrefab не назначен!");
                //enabled = false;
                return null;
            }

            var rigBAll = driverPrefab.GetComponent<RigBall>();
            if (rigBAll == null)
            {
                Debug.LogError("[UnitFasade] RigBall не найден!");
                //enabled = false;
                return null;
            }
            // AvatarFacade уже является визуальным корнем, который затем следует
            // за BallCenter. Поэтому центр нового физического тела должен совпасть
            // с его мировой позицией без дополнительного смещения на радиус.
            Vector3 spawnPosition = _avatarFacade.transform.position;
            _ballDriver = GameObject.Instantiate(driverPrefab, spawnPosition, Quaternion.identity);
            _ballDriver.name = $"PhysicsDriver ";

            Transform driverTransform = _ballDriver.transform;
            driverTransform.SetParent(_perentColliderContainer, true);
            driverTransform.position = spawnPosition;

            // Instantiate задаёт Transform, но для старта вдали от начала координат
            // явно фиксируем и физическое тело до первого шага симуляции.
            if (_ballDriver.TryGetComponent(out Rigidbody driverBody))
                driverBody.position = spawnPosition;
            Physics.SyncTransforms();

            _rigBall = _ballDriver.GetComponent<RigBall>();
            _rigBall.Owner = _avatarFacade.transform;
            _driver = _ballDriver.GetComponent<BallCharacterController>();
            
            
            if (_driver == null)
            {
                Debug.LogError("[UnitFasade] в spherePrefab нет BallCharacterController!", _ballDriver);
                //enabled = false;
            }
            
            return _driver;
        }

    }
}
