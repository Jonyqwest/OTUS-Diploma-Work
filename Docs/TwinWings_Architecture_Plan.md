# TwinWings — инструкция развёртывания канонической архитектуры (без внешнего ECS)

Документ — самодостаточная инструкция для ИИ-агента или разработчика, работающего в существующем Unity-проекте **TwinWings**.
Цель: развернуть канон из репозитория преподавателя (`Osis-zhez/unity-game-architecture`), **не используя внешний ECS-пакет** (LeoECS Proto / Lite / Morpeh **не ставить** — преподаватель разрешил без ECS), не сломать существующий контроллер полёта/крыльев, плагин реального ландшафта и наработки по мультиплееру, и к дате защиты **18 января** получить целостную игру.

---

## 0. Контекст, окружение и жёсткие правила

### Проверенные факты об окружении (проверено 2026-12-29)
- Корень Unity-проекта: `/Users/jaygaura/Documents/UNITY/OTUS-Diploma-Work`
- Версия Unity: **6000.3.14f1** (`ProjectSettings/ProjectVersion.txt`).
- ОС машины: **macOS** (PowerShell `pwsh` может отсутствовать — `deploy.ps1` **не запускать**, раскладывать файлы через `python3` / `cp`).
- Zenject уже стоит в `Assets/Plugins/Zenject` (сборка `Zenject`, есть `Zenject.csproj`).
- UniTask уже лежит локально: `Assets/Game/PLUGINS(Diplom)/UniTask/.../Runtime/UniTask.asmdef` (имя сборки `UniTask`).
- `com.unity.test-framework` стоит (`1.6.0`).
- **Newtonsoft Json (`com.unity.nuget.newtonsoft-json`) в `Packages/manifest.json` НЕ найден.** Установка — только после явного согласия пользователя («да»). Если ставить нельзя — согласовать с пользователем замену сейва на `UnityEngine.JsonUtility` с ручным `Version` и `[System.NonSerialized]`.
- Существующий игровой код лежит в `Assets/Game/Code` (компилируется в `Assembly-CSharp`, кроме `GamePlay/MiniGame` со своим `asmdef`). Сцены пользователя: `Assets/Game/!Scenes/Initialize.unity`, `Main.unity`, `SampleScene.unity`.
- Плагины контроллера и реального ландшафта (OWT / Open World Tile) пользователь **вынес в собственные asmdef** (2026-12-29, проверено):
  - Контроллер: `Character.Runtime` (`Assets/Game/PLUGINS(Diplom)/XR_Character_Contriller/Working files/Core/Character.Runtime.asmdef`, `autoReferenced: true`, rootNamespace `Core`). Его references: `JoystickPack.Runtime`, `Unity.InputSystem`, `Unity.XR.Management`, `Unity.RenderPipelines.Core.Runtime`, `Unity.RenderPipelines.Universal.Runtime`, `UnityEngine.UI`.
  - Основные точки входа контроллера: `Core.Character.Controllers.ControllerFacade` (главный фасад, биндинг юнита/камеры/роутера ввода через `BindUnit`/`Unbind`), `InputRouter` (`SetTarget`), `IControllable` / `IPossessable` / `IMovementConsumer` (пространства `Core.Character.Capsule`, `Core.Input.Interfaces`), `RunTimeConfigurator` (MonoBehaviour на `Rigidbody`, ссылается на `BallCharacterConfig` и применяет `rb.mass`, damping через `ApplyRigidbodySettings()`, `SetFlyMode()`), `BallCharacterConfig` (ScriptableObject с полями `maxRunSpeed`, `maxFlySpeed`, `flightTimeToMaxSpeed`, `glideGravityScale`, `acceleration` и др.), `PCInputProvider` / `VRInputProvider` реализуют `IInputProvider`.
  - Ландшафт (OWT): `WorldTiles.Runtime` (`Assets/Game/PLUGINS(Diplom)/Open World Tile plugin/WorldTiles.Runtime.asmdef`, namespace `WorldTile`, `references: ["UniTask"]`, `autoReferenced: true`) + `WorldTiles.Editor` (только Editor).
  - ВАЖНО: фасад `OWTFacade.cs` (namespace `Plugins.OpenWorldTile`, синглтон `OWTFacade.Instance`, свойство `IsWorldReady`, событие `OnWorldReady`, компонент рядом с `WorldStartPosition`) пользователь перенёс в `Assets/Game/Code/Infrastracture/Bridges/OWTFacade.cs` — то есть он лежит **в `Assembly-CSharp`**, а не внутри `WorldTiles.Runtime`. Наши asmdef-сборки не смогут напрямую писать тип `OWTFacade` в коде.
- `ProjectContext.prefab` в `Assets/Resources` у пользователя **нет** (проверено — конфликта двух ProjectContext не будет, пока не создать свой).
- Клон канонического репозитория уже лежит внутри проекта (в папке `working files`, Unity её игнорирует):
  - Репо: `/Users/jaygaura/Documents/UNITY/OTUS-Diploma-Work/working files/unity-game-architecture`
  - Скилл и канон: `<Репо>/plugins/unity-game-architecture/skills/unity-game-architecture/`
  - Канон (прочитать целиком перед работой): `ARCHITECTURE.md`
  - Общие шаблоны: `templates/common/Code/`
  - Эталонные шаблоны под Proto (`templates/ecs/proto/Code/`) — **только как образец для переписывания 6 файлов**, их нельзя копировать напрямую: там ссылки на `Proto` / `IEcsEntity` / аспекты.

### Жёсткие правила
1. **Ничего не удалять и не перезаписывать в `Assets/Game`, `Assets/Plugins`, `Assets/FST`.** Старый код и контроллеры остаются работать.
2. **Не править `Packages/manifest.json` без явного «да» пользователя.** Правки кода — только в новых папках (кроме точечного патча `ArchitectureSetup.cs`, см. этап 2, и подключения bridge-компонента на сцене).
3. **Git:** проект под git. Перед стартом убедиться, что рабочее дерево закоммичено пользователем или создать отдельную ветку `git switch -c twinwings-architecture` (с согласия пользователя; `git push` не делать).
4. Стиль канона (раздел 14): 3 пробела, Allman, `private readonly` поля `_camelCase`, `sealed` по умолчанию, без `#region` и шапок комментариев, **без `Update()` в обычных C#-классах** (тик идёт от состояния-цикла через `ModeFeature`), один MonoBehaviour = один файл с тем же именем.
5. Запреты канона (раздел 15) соблюдать: никакого `Container.Resolve` внутри игровой логики (только инъекция в конструктор), никаких C#-событий сервисов между слоями (факты через шины с очисткой в конце кадра), вью знает только презентер, презентер не знает вью.
6. **Разница терминов «режим» (обязательно понимать агенту):**
   - В каноне **«режим» (`Mode`) = экран игры**: `Boot`, `Menu`, `Game` (у каждого пара состояний `Load` + `Loop` и сцена).
   - В дизайне пользователя **«режим гонки» = правила заезда** (чекпоинты на время; обезвреживание ловушек; в перспективе сбор колечек). Они живут **внутри экрана `Game`** как стратегия/сценарий заезда (`IRaceScenario`), а НЕ как отдельные `GameStateId` и сцены.
   - Метамеханика (кошелёк «святости» + апгрейды крыльев) — **домен**; окно ангара/магазина прокачки использует тот же домен через `TrySpend` без его изменений — это буквально пример «Магазин» и проверка канона из раздела 17, шаг 8.

### Сверка с секретным ГДД Twin Wings (получен 2026-12-29)
- Файл ГДД хранится ТОЛЬКО в `working files/Private/GDD.md`. Эта папка добавлена в локальный `.git/info/exclude` (не коммитится) — проверено `git check-ignore`. **Никогда не копировать ГДД в отслеживаемые папки (`Docs/`, `Assets/`) и не выкладывать его содержимое в публичные репозитории.** В коде и презентации использовать названия мира/персонажей можно, сам файл ГДД остаётся приватным.
- Ключевые факты из ГДД:
  - Слоган: «Небеса никогда не ошибаются» / *Not Wrong* (с врат отпадает `Not` → получается `Wrong`; чертята пытаются стащить буквы `NOT`). Героиня — **Хара**, девушка-демонесса с сердцем ангела, попавшая в Рай по ошибке.
  - Основной цикл ГДД (раздел 3.1): **Хаб (Небеса) → Миссия/спуск на Землю (реальная локация по спутникам, исследование, гонки с ангелами, борьба за время пребывания) → Возвращение в Рай (по истечении времени пребывания или «смерти» — луч света, вознесение) → Прогрессия (рост доверия, новые зоны, эволюция моторики)**.
  - Ресурс **«Время пребывания» = «Сияние / Энергия крыльев»**: убывает на Земле, пополняется победами в гонках/заданиями, при потере сияния → луч света и автоматическое вознесение. «Алмазики» в ГДД — валюта монетизации (в дипломном прототипе реальные платежи/SDK биллинга НЕ делать; если нужна валюта покупки апгрейдов — использовать её как обычную внутриигровую валюту или заработок святости/сияния за гонки, без настоящих денег).
  - Flow Pipeline способностей (раздел 3.2) уже частично ложится на `BallCharacterConfig` контроллера: бег (`maxRunSpeed`), подкат/ускорение (`dartSlideDuration`, `DartState`), парение (`maxFlySpeed`, `glideGravityScale`), разгон до максимума (`flightTimeToMaxSpeed` — **меньше = лучше**, учитывать знак в формуле апгрейда!), манёвренность (`steeringSpeed`, `airControl`).
  - Динамический Хаб «Рай в хаосе» (разделы 4.1–4.5 ниже в файле): 5 фаз хаоса Рая, триггеры по числу выполненных миссий (0+ / 3+ / 7+ / 12+), визуал (погода/дождь/молнии/частицы/цветовая палитра), юмористические реплики Архангела («Сестра Хара…» → табличка «НАЧАЛЬСТВО ЗАНЯТО» → «Ну что, Хара…»).
- **ЧТО БЕРЁМ В ИТЕРАЦИЮ ДЛЯ ЗАЩИТЫ (из ГДД, без раздувания скоупа):**
  1. Игровая петля ГДД: Хаб (Небеса = экран `Menu`/хабовая сцена) → Спуск на Землю (трасса с реальным ландшафтом OWT + гонка на Flow-скоростях с ангелами-призраками «эффект потока») → Финиш или истечение «Сияния» (вознесение) → Возврат в Рай → Прогрессия.
  2. Метамеханика (двухслойная, но реализуется дёшево и обе части связаны петлёй):
     - **Тактический ресурс заезда «Сияние крыльев»**: таймер-шкала, убывающая на Земле (в фазе `Running`); победа в гонке/прохождение перезон пополняет сияние (даёт шанс выжить дольше и доехать дальше), падение до 0 → луч света + принудительное «вознесение» (переход по результатам). Начисление в чистых правилах домена.
     - **Мета-прогрессия между спусками**: валюта, заработанная в гонках, тратится на **эволюцию моторики крыльев** (апгрейд реальных полей `BallCharacterConfig` через рантайм-клон) и накапливает счётчик завершённых миссий в сейве. Рост доверия = уровни моторики/зоны.
  3. Визуальная мета-фишка хаба (очень дешёвая и эффектная на защите): **«Уровень хаоса Рая» в хабе** по числу завершённых миссий (фазы 1–5 из ГДД). Для MVP достаточно одного сервиса презентации/контроллера среды хаба, который по уровню хаоса меняет: интенсивность/цвет света и неба (URP/Lighting или простая смена настроек света), включает объект дождя/частиц/молний и меняет текст реплики/таблички Архангела на 2–3 характерные фразы из ГДД. Пять разных мини-ивентов и боёвку с бесами НЕ делать (упомянуть в roadmap). Если остаётся время — арт-деталь надписи на вратах `NOT WRONG` со съехавшими/пропавшими буквами `NOT` (один текст/объекты букв в хабе — сильный визуальный якорь из ГДД).
- **ЖЁСТКО ВЫНОСИТСЯ ЗА СКОБКИ ИТЕРАЦИИ (только в слайд «Развитие проекта»):**
  - Ад (`The Abyss`), механика «Поглощения» почвой и «почернение» героини, осколки памяти;
  - босс Люцифер, финальный твист и ветвящиеся диалоги/квесты, система заданий у архангелов в полном виде;
  - монетизация за реальные деньги, SDK покупок «алмазиков» (в прототипе никаких платежей!);
  - новые механики передвижения из Flow Pipeline, которых ещё нет в контроллере (магнитные рельсы, петли loop-de-loop, магнитный бег по отвесным стенам — только если уже работают; в план защиты их разработку НЕ включать);
  - настоящие толпы бесов с ИИ и футбол головами ангелов в хабе.
  Все эти идеи сильны, и преподавателю их достаточно увидеть в структурированном слайде «Дорожная карта развития после первой итерации» — так видно масштаб замысла, но не потеряна целостность готового билда.
- Формулировка темы диплома на слайде 2 должна совпадать с **утверждённой темой в заявлении/у преподавателя** (уточнить у пользователя: пользователь называл проект гоночной темой, а в ГДД жанр записан как «Атмосферный приключенческий экшен с упором на исследование и „поток“» — перед сдачей презентации согласовать одну точную формулировку).

---


### Сцены проекта, отдельная сцена трассы, Addressables и трассы как данные (зафиксировано 2026-12-29 поздно)
- **Факт по проекту:** рабочие сцены пользователя — `Assets/Game/!Scenes/Initialize.unity` (загрузочная) и `Assets/Game/!Scenes/Main.unity` (хаб). В `Initialize` стоит `BootStrap.prefab` со старым `Code.Infrastracture.GameBootsraper` (своя `GameStateMachine`, `AllServices` — сервис-локатор, `LoadingCurtain`, `PreloadMinigameState` — мини-игра ловли падающих колечек при загрузке с начислением колец в `PersistentProgressService`, затем `LoadLevelState` грузит `Main` и спавнит `Resources/Hero/Hero`).
  В `Main` уже стоят объекты `CharacterCameraControllerXR` (с `ControllerFacade`), `UnitManager`, контейнер `Units`, `PlayerINITPoint`, `OWT_Facade`, `Global Volume (облака)`. Вечная камера физически закреплена в `GlobalCameraService` (`DontDestroyOnLoad`, Mono/VR/Stereo). Сцены `Boot/Menu/Game` каркаса и `ProjectContext` пока НЕ созданы в проекте (меню Setup не запускалось).
- **Правило одного бутстрапа (обязательно!):** когда создадим `ProjectContext.prefab` в `Resources`, наш новый `BootstrapInstaller` начнёт автоматически стартовать `BootstrapState` при Play в ЛЮБОЙ сцене. Поэтому нельзя одновременно оставлять активным старый `BootStrap.prefab` в `Initialize` — будет два бутстрапа, две шторы и двойная загрузка/спавн. Переход: активировать новый `ProjectContext` как единственную точку входа, старый `BootStrap.prefab` в `Initialize` при этом выключить (не удалять — для быстрого A/B отката). Адаптировать `SceneName` и `MenuLoadState`/`GameLoadState` каркаса под реальные сцены (`SceneName.Menu = "Main"`, гоночная сцена своя), а не создавать лишние пустые сцены хаба.
- **Решение: первая гонка (тестовая/обучающая в Раю, первая по сюжету) — отдельная гоночная сцена**, подгружаемая **аддитивно (`LoadSceneMode.Additive`) поверх `Main`** (а не заменой хаба через Single):
  - Хаб `Main` остаётся в памяти → `ControllerFacade`/`CharacterCameraControllerXR` и состояние хаба не разрушаются, возврат из гонки = выгрузка аддитивной сцены + `ReturnToObserver`, без повторной инициализации хаба.
  - Гоночная сцена — **«чистая сцена трассы»**: без своих камер, без `EventSystem` и желательно без дублирующих `Directional Light`/глобальных Volume, чтобы не было конфликта с `GlobalCameraService` и настройками света хаба (свет/камера уже есть).
  - Во время активной гонки звать `SceneManager.SetActiveScene(raceScene)` (чтобы правильно работали свет/настройки сцены), на выходе — `SceneManager.SetActiveScene(hubScene)` и `UnloadSceneAsync` (через интерфейс `ISceneLoader` — расширить `LoadAdditiveAsync`/`UnloadAsync` в `Contracts` и реализации `Infrastructure/SceneLoader`, режимы видят только интерфейс). Штора показывается на время подгрузки (с `await UniTask.NextFrame()`).
- **Addressables:** пакет `com.unity.addressables` в проекте **не установлен** (старый `AssetProvider` грузит через `Resources.Load`). По канону (раздел 2) каркас не зависит от Addressables — всё за интерфейсами `Contracts`. Для защиты ставить Addressables и пересобирать группы адресов **не обязательно**: стандартная аддитивная загрузка сцен из Build Settings надёжнее и работает оффлайн. Интерфейс `ISceneLoader`/`ISceneAssets` спроектировать так, чтобы переход на Addressables потом был заменой одной реализации — это честный пример DIP/SOLID на защите.
- **Трасса — ДАННЫЕ (`TrackDefinition` ScriptableObject), единый источник правды:**
  - В сцене на этапе редактирования ставятся маркеры: стартовые слоты (`spawnSlots`, индекс слота + позиция + поворот), упорядоченные чекпоинты/перезоны (позиция, поворот, радиус/размер зоны, тип зоны), точки колечек, точка финиша. Редакторский инструмент (меню `TwinWings/Track/Collect Track Data`) собирает их в ассет `TrackDefinition` в `Data`: `trackId` (string), `trackVersion` (int), `sceneName`, `spawnSlots`, `checkpoints`, `ringPoints`, `finish`, награды/времена сложности, а также идентификатор/версию ландшафта или региона (`landscapeVersion` — если передвинули деревья на рельефе без смены чекпоинтов, призрак всё равно не должен идти сквозь новое дерево).
  - В рантайме сцена не является источником позиций: **данные `TrackDefinition` порождают рантайм-представление** (спавн/активация триггеров чекпоинтов и колец из данных через фабрику/билдер, рассадка призраков в слоты). Сцена-маркерка после сборки — только превью для редактирования, можно скрывать/выключать сгенерированные дубли.
  - Валидация трассы — чистые функции правил (`TrackRules.Validate(TrackDefinition)` — отсортированные/непустые слоты, уникальные `trackId`, `trackVersion >= 1`, радиусы чекпоинтов > 0, непустая последовательность чекпоинтов для режима чекпоинтов) с EditMode-тестами.
  - Призраки: записи реальных заездов (Memento + Repository с ключом `trackId` + `trackVersion` + `landscapeVersion` + `spawnSlot`) И **синтетические эталонные призраки из данных `TrackDefinition`** (проходят контрольные точки маршрута по графику времени под выбранную сложность — работают даже когда никто ещё не записал трек, всегда гарантируют «поток» на защите).

---

## 1. Карта будущих файлов

```
Assets/Code/                        (новая папка каркаса, корень неймингов TwinWings)
  Core/            TwinWings.Core            ID состояний, FrameStage, SceneName, InputChannel<T>
  Data/            TwinWings.Data            GameConfig (SO), GameProgress (корень сейва + Version), части сейва доменов
  Contracts/       TwinWings.Contracts       IState, IPayloadedState, IRouteState, ITickableState, IGameStateMachine,
                                             сервисы (IConfigService, ISceneLoader и т.д.), IChangeStateCommand,
                                             интерфейсы-мосты к Unity (IWingsFlightBridge, IWingsBridgeRegistry)
  Ecs/             TwinWings.Ecs             (название папки/неймспейса оставлено для совместимости шаблонов;
                                             внутри — НЕ внешний ECS, а C#-раннер систем кадра и шины фактов/запросов)
  Infrastructure/  TwinWings.Infrastructure GameStateMachine, StateFactory, инсталлеры, SceneLoader, CurtainService,
                                             ConfigService, SaveLoadService, ProgressService, SaveFileStorage
  Domains/         TwinWings.Domains         Holiness (кошелёк «святости» + апгрейды крыльев), Track/RaceProgress (правила
                                             чекпоинтов/таймера без слов сценария), UI доменов (View/Presenter/Input)
  Commands/        TwinWings.Commands        ChangeStateCommand (Menu / Game) и общие межрежимные команды
  Modes/           TwinWings.Modes           состояния Boot/Menu/Game (+ при необходимости Hangar), фичи MenuFeature/GameFeature,
                                             фазы гонки (подмашина внутри Game), системы сценария гонки, призраки, HUD, FlowModule
  App/             TwinWings.App             BootstrapInstaller (единственный корень композиции)
  Editor/          TwinWings.Editor          ArchitectureSetup (создание сцен/ProjectContext, ПАТЧ Build Settings!)
  Tests/EditMode/  TwinWings.Tests.EditMode  EditMode-тесты машины состояний, правил, агрегатов, презентеров, призраков

Assets/Scenes/      Boot.unity, Menu.unity, Game.unity   (создаётся каркасом; сцены пользователя не трогаем)
Assets/Resources/   ProjectContext.prefab, TwinWingsGameConfig.asset (имя из GameConfig.ResourcePath)
```

---

## 2. Адаптация канона под отсутствие внешнего ECS (ключевое отличие)

В `templates/common/Code/` есть НЕ все файлы: 6 файлов лежат только в `templates/ecs/<proto>/Code/` и привязаны к LeoECS. Нам нужно разложить `common` и **написать свои чистые C#-версии этих 6 файлов**, сохранив публичные сигнатуры, чтобы остальные шаблоны скомпилировались без переписывания.

### 2.1. Что меняем в сборках (`asmdef`)
- Во ВСЕХ `.asmdef` удалить элемент `"__ECS_REFS__"` из `references` (делать через `json.load` / `json.dump`, чтобы не получить висящую запятую и невалидный JSON).
- Во всех своих сборках `autoReferenced: false`, **КРОМЕ `TwinWings.Contracts`**.
- Для `TwinWings.Contracts` поставить `"autoReferenced": true`. Причина: часть клеевого кода, например `OWTFacade.cs`, живёт в `Assembly-CSharp` (у папки `Assets/Game/Code` нет asmdef), а сборка с asmdef **не может ссылаться на `Assembly-CSharp`** (Unity это запрещает). Зато `Assembly-CSharp` видит сборки с `autoReferenced: true`, а MonoBehaviour-мосты из `Assembly-CSharp` смогут реализовывать интерфейсы из `Contracts`. В `Contracts` лежат только чистые C#-интерфейсы без логики, поэтому нарушения слоёв нет. Для прямых ссылок на контроллер/ландшафт в сборках мостов добавлять в их `references` явно `"Character.Runtime"` и/или `"WorldTiles.Runtime"`.
- Проверить имена ссылок в asmdef: `"Zenject"`, `"UniTask"` (проверить фактические имена asmdef: `find Assets/Plugins/Zenject Assets/Game -name "*.asmdef" | grep -E 'Zenject|UniTask.asmdef'`). Ссылки на `"Unity.InputSystem"` / XRI добавлять в `asmdef` **только** если какой-то файл этой сборки реально использует эти пакеты.

### 2.2. Состав `TwinWings.Ecs` без внешнего ECS
Перед написанием прочитать, как именно используют эти типы шаблоны из `common` (`GameStates.cs`, `MenuStates.cs`, `GameFeature.cs`, `MenuFeature.cs`, `FlowModule.cs`, `EcsInstaller.cs`, `BootstrapInstaller.cs`). Держать сигнатуры, которые они ожидают.

1. `Ecs/FeatureContracts.cs` — уже есть в `common` (`IFeatureModule`, `IModeSystem`, `ModeSystem` с `Init/Run/Destroy`). Брать из `common` без изменений.
2. `Ecs/EcsWorldService.cs` (написать самим):
   - интерфейс `IEcsWorldService { void RegisterCleanup(ICleanupParticipant participant); void Clear(); }` (или минимум `void Clear()` — сверить по использованию в шаблонах);
   - класс `EcsWorldService : IEcsWorldService` хранит список зарегистрированных очистителей шин и по `Clear()` вызывает их очистку. Никаких сущностей и пулов ECS здесь нет.
3. `Ecs/ModeFeature.cs` (написать самим):
   - `public abstract class ModeFeature`, конструктор `(IEcsWorldService ecs, IInstantiator instantiator)` — сохранить, чтобы наследники `GameFeature` и `MenuFeature` работали без правок;
   - хранит `List<(int stage, IModeSystem system)>`;
   - `protected abstract void Compose();` (сверить имя/видимость с наследниками);
   - `AddSystem<T>(int stage) where T : class, IModeSystem` — создаёт систему через `_instantiator.Instantiate<T>()` (зависимости приходят в конструктор от Zenject!), добавляет в список и сортирует по `stage` (`OrderBy(s => s.stage)`);
   - `AddModule<T>() where T : class, IFeatureModule` — создаёт модуль через `_instantiator` и вызывает `Install(this)`;
   - `Init()` → вызывает `Init()` всех систем по порядку этапов; `Tick()` → вызывает `Run()` всех систем по порядку этапов; `Destroy()` → вызывает `Destroy()` в обратном порядке и `_ecs.Clear()`.
   - Публичные имена методов сверить с вызовами в `GameStates.cs` и `MenuStates.cs` (канон 5.2 зовёт `_feature.Init()`, `_feature.Tick()`, `_feature.Destroy()`).
4. `Ecs/Events.cs` — структуры/классы данных фактов, если нужны (например `readonly struct WalletChangedFact { public readonly int Balance; public readonly int Delta; ... }` и `FlowStateRequest`).
5. `Ecs/EventBuses.cs` (из `common`, дополнить) — интерфейсы шин:
   - `IFlowEvents`: `void RequestState(GameStateId id, string key);` + метод потребления `bool TryConsumeRequest(out GameStateId id, out string key);` (один обработчик, запрос живёт до обработки — по канону 7.3).
   - `IWalletEvents`: `void Changed(int balance, int delta);` + чтение фактов кадра `IReadOnlyList<WalletChangedFact> Facts { get; }` (и внутренний `void ClearFacts()`, доступный очистителю). **Не использовать C# `event Action`** — канон 15 запрещает C#-события сервисов между слоями; показ читает список фактов на более позднем этапе `FrameStage.Presentation`, а в `Cleanup` они стираются.
6. `Ecs/EventBusesImpl.cs` — чистые C# реализации `FlowEvents` и `WalletEvents` (очередь/одно поле запроса и `List<WalletChangedFact>` с очисткой; сброс на выходе из режима через `EcsWorldService.Clear()`).
7. `Ecs/CleanupEventsSystem.cs` — `sealed class CleanupEventsSystem : ModeSystem` на этапе `FrameStage.Cleanup` (значение имени константы сверить в `Core/FrameStage.cs`; в `FlowModule.cs` шаблона используется `FrameStage.Cleanup` и `FrameStage.EndOfFrame`), в `Run()` вызывает `_world.ClearFactsOnly()` / очистку фактов кадра, но **не стирает** необработанный запрос смены состояния до его обработки (запрос обрабатывается на этапе `EndOfFrame`, до `Cleanup` — поэтому стирать его в `Cleanup` безопасно, но проверить порядок обработки `ChangeStateSystem`).
8. `Modes/Flow/ChangeStateSystem.cs` (написать самим; оригинал лежит в `templates/ecs/proto/Code/Modes/Flow/ChangeStateSystem.cs` — открыть как образец, но убрать ECS-запросы сущностей):
   - обычный `ModeSystem` с конструктором `(IFlowEvents flowEvents, IGameStateMachine states, ICurtainService curtain)` (точное имя интерфейса шторы взять из `Contracts/Services.cs`);
   - в `Run()`: если `_flowEvents.TryConsumeRequest(out var id, out var key)` — `_curtain.Show()` и `_states.Schedule(id, key)` (проверить точную сигнатуру `Schedule` в `Contracts/States.cs`).
9. `Ecs/EcsInstaller.cs` (из `common`) — регистрирует `IEcsWorldService` → `EcsWorldService` (`AsSingle()`), `IFeatureFactory` → `FeatureFactory` (`AsSingle()`), `IFlowEvents` → `FlowEvents` (`AsSingle()`), `IWalletEvents` → `WalletEvents` (`AsSingle()`).
10. `BootstrapInstaller` и `App.asmdef` — проверить, что `EcsInstaller.Install(Container);` на месте, а ссылки на внешние ECS-типы отсутствуют.

> Почему это легитимно и что говорить преподавателю: в каноне слой `Ecs` (раздел 7.5–7.6) и так является изолируемым адаптером. Здесь он реализует тот же контракт (`ModeFeature` по `FrameStage`, шины фактов/запросов, очистка в конце кадра) на чистом C#, потому что физика полёта и контроллер VR/ПК физически не переносятся на ECS, а сложный ECS-мир для сценария заезда избыточен. Домены, состояния, команды, MVP и сейв от этого **полностью идентичны канону**.

---

## 3. Этапы работ (строго последовательно, каждый этап — с проверкой)

### Этап 0. Подготовка и страховка
1. Спросить пользователя про ГДД: **напомнить, чтобы он прислал файл ГДД TwinWings** (он обещал прислать — прочитать ГДД до настройки чисел механик, валюты и апгрейдов).
2. Убедиться, что Unity Editor либо закрыт на время пакетных операций, либо открыт и доступен для проверки компиляции (пользователь видит Console). Зафиксировать состояние git (коммит текущих изменений самим пользователем или ветка `twinwings-architecture` с его разрешения).
3. Скопировать канон в проект для справки: скопировать `ARCHITECTURE.md` репозитория в `Docs/ARCHITECTURE.md` (только если файла ещё нет).
4. Проверить имена asmdef Zenject и UniTask командой поиска по файловой системе, записать их точные `"name"` для ссылок.

### Этап 1. Пакеты (только с «да» пользователя)
1. Получить у пользователя разрешение на `Newtonsoft Json`. При «да» — добавить `"com.unity.nuget.newtonsoft-json": "3.2.1"` в `Packages/manifest.json` (версию сверить по доступной в Unity или взять актуальную из документации пакета), открыть Unity и дождаться компиляции. При отказе/отсутствии сети — согласовать `JsonUtility` и заменить `using Newtonsoft.Json` / `[JsonIgnore]` на `[System.NonSerialized]` в сейвах.
2. Внешний ECS **не ставить**. `manifest.json` после этого не трогать без новой просьбы.

### Этап 2. Раскладка каркаса и сборка чистого C#-адаптера (цель: 0 ошибок компиляции)
1. Выполнить скрипт (python3), который:
   - копирует `templates/common/Code/*` в `Assets/Code/`;
   - переименовывает файлы с `__ROOT__` в имени на `TwinWings`;
   - заменяет текст `__ROOT__` → `TwinWings` во всех `.cs`, `.asmdef`, `.json`;
   - убирает `"__ECS_REFS__"` из всех `.asmdef` через `json.load`/`json.dump` (и лишние запятые не оставляет, так как парсит JSON);
   - проверяет `grep -rn "__ROOT__\|__ECS_REFS__" Assets/Code` → должно быть пусто.
2. Написать 6 файлов чистого C#-адаптера по разделу 2.2 (`ModeFeature.cs`, `EcsWorldService.cs`, `Events.cs`, `EventBusesImpl.cs`, `CleanupEventsSystem.cs`, `Modes/Flow/ChangeStateSystem.cs`), дополнить `EventBuses.cs`.
3. Проверить все `.asmdef` по таблице раздела 3 канона: ссылки строго вниз, `Modes` **не ссылается** на `Infrastructure` (всё нужное идёт через `Contracts`). В `Tests/EditMode` дописать в `references` только реально используемые сборки (`TwinWings.Commands`, `TwinWings.Modes` — только если тесты их используют). Поставить `autoReferenced: true` **только** в `TwinWings.Contracts.asmdef`.
4. **ПАТЧ `Assets/Code/Editor/ArchitectureSetup.cs` ДО запуска его меню-пункта (обязательно!):**
   - в оригинале строка `EditorBuildSettings.scenes = scenes.ToArray();` **затирает сцены пользователя** в Build Settings. Заменить на объединение: взять `EditorBuildSettings.scenes.ToList()`, добавить новые сцены `Boot/Menu/Game`, если их путей ещё нет, сохранить прежние (`Initialize`, `Main` и т.д.) и присвоить `ToArray()` (можно поставить `Boot` первой в списке, но прежние сцены НЕ удалять).
   - проверить пути в файле: сцены создаются в `Assets/Scenes/Boot.unity`, `Menu.unity`, `Game.unity` — с пользовательскими `Assets/Game/!Scenes/*.unity` не пересекаются.
5. **Проверка этапа:** в Unity Editor 0 ошибок в Console (если Unity открыт — дать ему перекомпилировать и попросить пользователя прислать ошибки, либо запустить batchmode-проверку только при закрытом редакторе, см. раздел 4). Если есть ошибки — исправлять ТОЛЬКО внутри `Assets/Code`, не трогая `Assets/Game`.

### Этап 3. Сцены, ProjectContext и шаблонные тесты (цель: работает Boot → Menu → Game → Menu)
1. Попросить пользователя нажать в Unity пункт меню **`TwinWings/Setup/Create Scenes and Project Context`** (или выполнить через Unity MCP, если мост установлен). Проверить лог `[Setup] Done`, наличие `Assets/Resources/ProjectContext.prefab`, `TwinWingsGameConfig.asset` и 3 новых сцен в Build Settings рядом со старыми сценами пользователя.
2. Открыть `Assets/Scenes/Boot.unity` и нажать Play. Ожидаемый сценарий из `SKILL.md` (пока UI на `OnGUI`, это нормально и заменяется позже): меню → «Play» → игра с кнопками «Earn»/«Spend» и «To menu», баланс сохраняется после перезапуска Play. Все фазы — через штору, без чёрного экрана.
3. Запустить EditMode-тесты шаблона: `Window → General → Test Runner → EditMode → Run All` (`GameStateMachineTests`, `WalletTests`, `InputChannelTests`, `WalletPresenterTests`). Все зелёные — только после этого идти дальше.

### Принятые пользователем решения по петле и валюте (зафиксировано 2026-12-29 вечером)
- **Валюта апгрейдов = «Колечки» (они же «нимбики», золотые кольца-нимбы).** Собираются в гонке на трассе (визуально парящие золотые кольца, подбор по триггеру — в духе колец Соника), зачисляются на баланс мета-кошелька на финише (или при вознесении по правилу сценария) и тратятся на апгрейды моторики. **Кристалы «Святость» в первую итерацию НЕ входят — скрываем.** «Сияние крыльев» остаётся отдельным ресурсом-таймером времени пребывания на Земле (не путать с валютой!).
- Название проекта/тема для презентации: **Twin Wings** (как в ГДД). Слоган: «Небеса никогда не ошибаются» / *Not Wrong*.
- **Контроллер заморожен**: новые фичи/способности в контроллер не добавляем, допускаются только исправления глюков. Всё остальное делаем каркасом, мостами и конфигами.
- **Хаб = живая 3D-сцена с бесшовным переходом в гонку (не статичное меню поверх картинки):**
  1. В хабе камера парит в ограниченном объёме (свободный/обзорный полёт в пределах зоны хаба).
  2. Игрок мышью/тачем/контроллером выбирает доступную зону/миссию (например, гоночную тестовую локацию на Земле).
  3. В выбранную локацию спавнится Хара, камера **плавно подлетает и встраивается в неё** (привязка камеры/переход управления к контроллеру — у пользователя это УЖЕ РАБОТАЕТ, находим и переиспользуем существующие скрипты подлёта/привязки камеры, а не пишем заново).
  4. Так достигается **бесшовный переход к гонке** (отсчёт стартует после подлёта/привязки камеры).
  5. После финиша/вознесения камера **отпускает персонажа**, всплывает UI результатов/прокачки, а камера плавно переводится на исходную обзорную позицию хаба.
  6. Следующие «комнаты»/регионы работают по тому же принципу: выбрали регион → спавн Хары → подлёт и привязка камеры.
- **Следствие для машины состояний и сцен:** `Menu` = состояние хаба (обзорная камера + UI зон), `Game` = состояние заезда (камера на Харе, управление персонажем). **Не перезагружать сцену мира при каждом входе/выходе из заезда**, если хаб и зоны живут в одной основной сцене: сцена мира загружается один раз при входе в хаб (`MenuLoadState`), а `GameLoadState` готовит заезд (спавн/сброс Хары в стартовый слот, применение апгрейдов, подготовка чекпоинтов и призраков, подлёт камеры) и при необходимости **догружает зону региона Additive** через `ISceneLoader` (интерфейс из `Contracts`, реализация в `Infrastructure`). Штора `CurtainService` используется только когда есть реальная длительная загрузка/выгрузка зоны (не ради галочки на каждый заезд). На выходе из заезда (`GameLoopState.Exit()` → обратно в хаб) сцена мира НЕ выгружается: останавливаются системы гонки, камера через мост возвращается в обзор, UI результатов показывается поверх хаба.

---

### Этап 4. Домены метамеханики по ГДД: «Сияние крыльев», валюта и эволюция моторики (замена примера Wallet)
1. Валюта и ресурсы — строго развести, чтобы не получилось три валюты одновременно:
   - **«Сияние крыльев» (`Radiance` / время пребывания на Земле)** — расходуемый ресурс заезда: в фазе `Running` убывает со временем (`decayPerSecond` из `GameConfig`), пополняется фактами прохождения перезон/чекпоинтов и победы в гонке (`AddRadiance`). При `Radiance <= 0` агрегат публикует факт исчерпания сияния, а **режим (сценарий заезда)** запускает фазу «Вознесения» (луч света на героине — простой `Light`/`LineRenderer`/VFX-объект + звук, затем переход к итогам/в Хаб через `IChangeStateCommand`). Агрегат про вознесение и победу НЕ знает — он хранит только ресурс и его правила (канон 6.1).
   - **Внутриигровая валюта прогрессии = «Колечки» (нимбики, `RingsWallet` / `IRingsWallet`)** — ОДНА валюта (решение пользователя; «Святость»-кристалы НЕ реализуем в первой итерации и не заявляем в UI). Реализуется на шаблоне `Wallet` из каркаса: `Balance` (целое), `AddRings(int amount)`, `TrySpend(int price)`. Во время заезда собранные кольца — отдельный счётчик заезда `CollectedRings` (в домене прогресса трассы или в рамках кошелька с разделением «собрано за заезд»/«банк в сейве»); на финише/вознесении режим вызывает `AddRings(CollectedRings)` по правилу сценария (например зачислить всё при финиши, половину при вознесении — числа в `GameConfig`). Во всех слайдах и UI используем единый термин «Колечки».
   - **Прогрессия моторики (эволюция крыльев)** — уровни апгрейдов крыльев внутри того же домена кошелька/прогрессии: `RunSpeedLevel` (бег `maxRunSpeed`), `FlySpeedLevel` (полёт `maxFlySpeed`), `BoostRampLevel` (разгон `flightTimeToMaxSpeed` — время уменьшается!), `ControlLevel` (манёвренность `steeringSpeed` / `airControl`). Начальные значения параметров читать из базового конфига, а не хардкодить в классе.
   - Чистые правила `UpgradeRules` (без MonoBehaviour): цена следующего уровня (например `BasePrice * (level + 1)`), предел уровня (например 5), `CanBuy(balance, level, price)`. Формулы пересчёта целевых физических параметров из базовых + уровней — тоже чистые функции (возвращают DTO `WingTuningData`): например `MaxFlySpeed = baseFlySpeed * (1 + 0.08f * flyLevel)`, а `FlightTimeToMaxSpeed = baseTime / (1 + 0.12f * rampLevel)` (деление на множитель, чтобы время падало, а не росло — проверить глазами в тесте!).
2. Агрегат домена прогрессии (`UpgradeAggregate` + интерфейс `IUpgradeWallet`/`IUpgradeProgress`): кошелёк валюты апгрейдов (`Balance`), методы `AddCurrency(int amount)` и `TryBuyUpgrade(WingUpgradeId id)` (проверяет правила через `UpgradeRules`, списывает валюту через `TrySpend`, увеличивает уровень, публикует факты через шину событий, не кидает исключения при нехватке). Также хранит счётчик завершённых миссий/спусков (`CompletedMissions`, метод `RegisterCompletedMission()`) и публикует факт смены уровня хаоса Рая (фазы ГДД: `<3` → фаза 1, `>=3` → фаза 2, `>=7` → фаза 3, `>=12` → фаза 4 — но правила фаз живут в чистой функции `ChaosRules.GetPhase(completedMissions)`).
   - Сохранение: агрегат реализует `ISaveParticipant` (`LoadProgress` / `UpdateProgress`), часть сейва в `GameProgress` (баланс, уровни, `CompletedMissions`; при отсутствии части сейва — `??=` значений по умолчанию). Всё переживает выход в меню и перезапуск Play. Механизм автосбора участников сейва проверить в `SaveLoadService.cs` шаблона.
   - UI домена: по шаблону `View → Presenter → InputChannel намерений` (`View` — MonoBehaviour с `[Inject] Construct`, знает только презентер; `Presenter` — синглтон, не импортирует тип вью, хранит последний снимок баланса/цен/уровней для позднего подписчика, сброс `ResetSession()`).
3. Применение апгрейдов к реальному полёту — через мост из этапа 5 (агрегат сам MonoBehaviour контроллера не трогает! Режим/система режима читает уровни агрегата, прогоняет через `UpgradeRules.BuildTuning(...)` и вызывает `IWingsFlightBridge.ApplyTuning(...)` на рантайм-клоне конфига).
4. Фаза хаоса Рая в Хабе (дешёвый визуальный плюс по ГДД): компонент в хабе/меню-сцене подписывается на события презентера/получает фазу из чистых правил `ChaosRules.GetPhase(CompletedMissions)` при входе в Хаб и при возвращении из гонки. По фазе 1–4 (фаза 5 «Восстановление» — только если будет готовый финальный бейдж/победа, иначе оставить как сюжетный эпилог в слайде) применяет готовые пресеты: свет/цвет неба, включение объекта дождя/частиц, и строку реплики или текстовую табличку Архангела («Сестра Хара, ваша миссия важна…» → «Хара, быстрее! У нас тут небольшие проблемы с вратами…» → табличка «НАЧАЛЬСТВО ЗАНЯТО»). Никакого ИИ чертей в MVP не требуется (если есть 1–2 декоративные модели чертят — можно расставить статично по пресету фазы).
5. Тесты EditMode: покупка за достаточную сумму списывает и повышает уровень; при нехватке возвращает `false` и баланс/уровень не меняются; формула времени разгона с ростом уровня уменьшается; убывание сияния и пополнение не выводят ресурс за пределы `[0, MaxRadiance]`; загрузка `GameProgress` без части домена (`null`) заполняет значения по умолчанию через `??=`; `ChaosRules.GetPhase` на границах `0, 3, 7, 12` возвращает правильные фазы.

### Этап 5. Склейка с реальным контроллером и реальным ландшафтом (мосты, без переписывания плагинов)
Раз контроллер и ландшафт уже вынесены пользователем в `Character.Runtime` и `WorldTiles.Runtime` (`autoReferenced: true`), наши asmdef-сборки могут ссылаться на них напрямую, добавив `"Character.Runtime"` и/или `"WorldTiles.Runtime"` в `references` нужного asmdef (ссылки между asmdef не наследуются автоматически — указывать явно). Для чистоты слоёв прямые ссылки на типы плагинов размещать **только в адаптерах/мостах** (инфраструктура/слой мостов), а в `Contracts` оставлять только чистые C#-интерфейсы и простые DTO/struct-данные (Vector3/Quaternion/числа), чтобы домены и режимы не знали о классах плагинов.

1. Проверить на сцене/префабе героя, какой GameObject/иерархия стоит за игроком (уточнить у пользователя: сфера/ball контроллер + `ControllerFacade` + крылья/анимация `FST`), найти `ControllerFacade` и `RunTimeConfigurator`.
2. В `TwinWings.Contracts` (у него `autoReferenced: true`, поэтому и мосты из `Assembly-CSharp`, и наши новые сборки видят эти интерфейсы) создать чистые интерфейсы мостов:
   - `IWingsFlightBridge`: `Vector3 Position`, `Quaternion Rotation`, `float Speed`, методы `ApplyTuning(WingTuningData tuning)` (`WingTuningData` — простой класс/структура с числовыми полями в `Contracts` или `Data`, например `MaxFlySpeed`, `MaxRunSpeed`, `FlightTimeToMaxSpeed`, `GlideGravityScale`, `Acceleration`), `SetControlEnabled(bool enabled)` (блокировка управления в отсчёте и после финиша), `Teleport(Vector3 pos, Quaternion rot)`.
   - `IOpenWorldBridge` (для OWT): `bool IsWorldReady`, `UniTask WaitForWorldReadyAsync(CancellationToken ct)` (UniTask доступен через ссылку на `UniTask` в asmdef, либо `Task`/коллбек — проще использовать `UniTask`, добавив `"UniTask"` в references `Contracts`? НЕТ: ссылка `Contracts` на `UniTask` допустима — канон раздел 3 сам разрешает `Contracts` → `UniTask`. Сверить, что `"UniTask"` добавлен в `Contracts.asmdef`), `Vector3 GetSafeSpawnPosition()` (или готовая позиция высоты спавна).
   - Реестр/получение мостов — через инъекцию Zenject или реестр `IBridgeRegistry` (`Current` для крыльев и OWT): MonoBehaviour-мост регистрирует себя в реестре при инъекции/старте и снимается при уничтожении, а системы режима получают интерфейс из `Contracts` без `FindObjectOfType` и без `OWTFacade.Instance` в доменах.
3. Где размещать MonoBehaviour-мосты:
   - **Контроллер (`WingsFlightBridge`)** — лучше всего в **новой отдельной сборке мостов** (например, папка `Assets/Game/Integration/` с `TwinWings.Bridges.asmdef`, references: `"TwinWings.Contracts"`, `"Character.Runtime"`, `"UniTask"`, `"Unity.InputSystem"` — при необходимости типов Input System). Тогда он напрямую видит `ControllerFacade`, `RunTimeConfigurator`, `BallCharacterConfig` и `IControllable`, не переживая за `Assembly-CSharp`. Вариант «мост в `Assembly-CSharp`» тоже допустим, но новая сборка чище для презентации.
     - **КРИТИЧНО про `BallCharacterConfig`:** это общий `ScriptableObject`-ассет, и `RunTimeConfigurator` держит на него прямую ссылку (`characterConfig.mass` и т.д.). **Нельзя менять поля этого ассета в рантайме напрямую** — в Editor они сохранятся в ассет после выхода из Play, а апгрейды протекут между заездами. В `ApplyTuning` на старте заезда создавать **рантайм-клон**: `_runtimeConfig = Object.Instantiate(originalConfig)`, присвоить `runTimeConfigurator.characterConfig = _runtimeConfig`, выставлять поля клона по `WingTuningData` и вызывать `runTimeConfigurator.ApplyRigidbodySettings()` (и при необходимости `SetFlyMode()`). На `Destroy()` моста `Object.Destroy(_runtimeConfig)`.
     - **Блокировка управления (`SetControlEnabled`)** — не отключать сразу весь GameObject героя с физикой. Использовать механизм контроллера: посмотреть `InputRouter.SetTarget` / `ControllerFacade.BindUnit`/`Unbind` или ввести флаг паузы ввода через `IInputProvider` (согласовать с пользователем самый мягкий способ, чтобы Rigidbody и камера не ломались).
     - Позиция/поворот/скорость для гонки и треков призраков берутся из физического тела/драйвера (`Rigidbody` шара или `IPossessable`/`IControllable` юнита), а не из визуальной модели крыльев (она сглаживается и может запаздывать).
   - **Бесшовная камера Хаб ↔ Хара (`IHubCameraBridge`)** — реальные классы контроллера (проверено в коде): общий объект камеры, который пользователь называет `CharacterCameraControllerXR` (одна вечная камера на проект), управляется классами `Core.Character.Controllers.ControllerFacade` и `Core.Character.Controllers.UnitManager`; аватары — `AvatarFacade` (`Core/Avatar/AvatarFacade.cs`, реализует `IControllable`, `IViewModeSwitchable`), обзорный полёт — `HoverObserverBody` (Ball_Spectator). **Фабрики спавна аватаров пользователь ещё не делал** — это наша задача в `TwinWings` (фабрика/сервис спавна Хары через Zenject, см. ниже).
     - Рабочие публичные API: `UnitManager.RefreshUnits()` (собирает `AvatarFacade` со сцены), `UnitManager.Possess(int index)` → `ControllerFacade.Possess(AvatarFacade)` (передача управления юниту, камера сама перелетает к его цели), `ControllerFacade.ReturnToObserver(bool placeAboveCurrentUnit = true)` (возврат вечной камеры в Ball_Spectator над текущим юнитом), `ControllerFacade.IsObserverActive`, `ControllerFacade.CurrentDriver`.
     - **Обязательно отключить `UnitManager.autoCycle`** (в текущем классе это тестовый автоцикл смены юнитов каждые `cycleInterval` секунд — на гонке это будет срывать управление). Переключение юнитов делаем ТОЛЬКО программно из состояний/мостов. Горячие клавиши Tab/Escape внутри `UnitManager.Update()` — это демо-ввод самого плагина; при необходимости ограничить их действие на время гонки аккуратной настройкой (не ломая VR/ПК-ввод контроллера, согласовать правку с пользователем).
     - Обернуть всё это в `IHubCameraBridge` с операциями: `FocusZone(...)` (позиционирование/плавный полёт обзорного юнита к точке выбранной зоны), `PossessCharacterAsync(CancellationToken ct)` (спавн/активация Хары через нашу фабрику → `UnitManager.RefreshUnits()` → `Possess` Хары; завершение — когда контроллер уже управляет ею, при необходимости подождать кадр/завершение перелёта камеры), `ReturnToHubOverviewAsync()` (`ControllerFacade.ReturnToObserver(placeAboveCurrentUnit: true)` — камера сама плавно уходит в наблюдателя над Харой, никаких отдельных камер и `Camera.main`-свопов не создаём).
     - Вход в `Countdown` гонки — только после завершения `PossessCharacterAsync` (управление уже у Хары), выход в хаб после финиша — через `ReturnToHubOverviewAsync` с последующим показом UI итогов.
   - **Ландшафт (`OwtTerrainBridge`)** — так как `OWTFacade.cs` сейчас лежит в `Assembly-CSharp`, простейший путь: положить `OwtTerrainBridge : MonoBehaviour, IOpenWorldBridge` тоже в `Assembly-CSharp` (например, в ту же папку `Assets/Game/Code/Infrastracture/Bridges/`), там напрямую обращаться к `OWTFacade.Instance.IsWorldReady` и ожиданию `OnWorldReady` (превратив его в `UniTask` через `UniTaskCompletionSource`, безопасно проверив уже выставленный `IsWorldReady`, чтобы не зависнуть навсегда). Альтернатива без синглтона `Instance` — обращаться через публичные классы `WorldTile` из `WorldTiles.Runtime` напрямую из сборки `TwinWings.Bridges`. В системах/доменах TwinWings использовать только `IOpenWorldBridge` — синглтон `OWTFacade.Instance` никогда не вызывается из доменов и систем канона.
   - Внимание: сцена `Game.unity` каркаса создаётся пустой с камерой и `SceneContext`. Для трассы пользователя есть два пути (выбрать простейший и обсудить с пользователем):
     - **Путь А (рекомендуется на старте):** `SceneName.Game` указывает на новую сцену `Game.unity`, а содержимое трассы (или аддитивная подгрузка сцены трассы пользователя с `LoadSceneMode.Additive` в `GameLoadState` после основной сцены) подгружается инфраструктурным сервисом. Тогда сцены `Menu` и `Game` остаются по канону, а `Main.unity` пользователя подгружается аддитивно.
     - **Путь Б:** скопировать настройки/объекты трассы в `Game.unity`. Не переносить вручную всю тяжёлую сцену без необходимости.
   - Проверить `SceneName` и `SceneLoader` в шаблоне: загрузка сцен идёт через сервис инфраструктуры; если используем Additive-подгрузку трассы, добавить метод в интерфейс инфраструктурного сервиса `Contracts` и реализацию в `Infrastructure` (режимы по-прежнему видят только интерфейс из `Contracts`).

### Этап 6. Гонка: фазы внутри режима, чекпоинты, домен трассы и HUD (цель: законченный заезд)
1. Состояния внутри `Game` — по **разделу 5.4 канона (подмашина фаз внутри режима)**, НЕ новыми `GameStateId`:
   - Подготовка: `GameLoadState` применяет апгрейды (`IWingsFlightBridge.ApplyTuning` на рантайм-клоне), расставляет Хару в стартовый слот и ждёт `IHubCameraBridge.PossessCharacterAsync()` — отсчёт не стартует до завершения подлёта/привязки камеры.
   - `Countdown` (3…2…1, управление крыльями через `SetControlEnabled(false)` выключено) → `Running` (`SetControlEnabled(true)`, идёт таймер заезда и убывает «Сияние») → `Finished` (показ результата, начисление собранных **колец** в `IRingsWallet`, +1 к `CompletedMissions`, сохранение записи трека призрака, кнопки «Ещё раз» / «В хаб» / «Прокачка»).
   - Фаза «Вознесения» при обнулении сияния (луч света → переход к результатам) — альтернативный выход в `Finished`, по правилу сценария.
   - Фазы — явный сервис/маленькая машина фаз с чтением `CurrentPhase` (канон 5.4); системы режима реагируют на смену фазы, а не спрашивают «мы в режиме Game?» (системы `GameFeature` существуют только пока жив `GameLoopState`).
2. Чекпоинты и правила трассы:
   - Модель/домен прогресса трассы (`TrackProgressAggregate` или сервис домена): упорядоченный список индексов чекпоинтов, текущий индекс, время прохождения, `TrackId` и `TrackVersion` (конфиг трассы). Методы `PassCheckpoint(int index)` (валидирует порядок и проигнорирует повтор/чужой чекпоинт) и факты `CheckpointPassed(current, total)` через шину.
   - MonoBehaviour триггеры чекпоинтов/перезон в мире (`CheckpointTrigger` — простой компонент с индексом чекпоинта, через `OnTriggerEnter` проверяет тег/компонент героя) не знают правил победы: они шлют сигнал в канал/шину входа режима или вызывают сервис-вход режима через инъекцию. Условие победы режима («пройдены все чекпоинты» или «обезврежены все ловушки») проверяет **система сценария режима** (`FrameStage.Scenario`), читая факты/состояние домена.
   - Слова «победа», «режим» — в режиме и его конфиге `IRaceScenario`, не в агрегате домена (канон 6.1 и 15).
3. Стратегия «режима гонки» внутри `Game`:
   - `IRaceScenario` (или чистый объект правил заезда, создаваемый по `RaceScenarioId` из конфига/параметра входа): `ScenarioId`, правила победы, награда в «святости», набор активных целей (чекпоинты / точки ловушек).
   - Этап 6 — реализовать сценарий `CheckpointRace` (чекпоинты + перезоны, таймер, награда). Структуру сделать такой, чтобы `TrapDisarm` (обезвреживание ловушек: те же точки трассы, взаимодействие с ловушкой, победа — когда обезвреживаются все) добавлялся отдельным классом сценария без переписывания контроллера и домена кошелька. Разные наборы систем/параметров подключать через `GameFeature.Compose()` или модуль сценария.
4. HUD заезда по MVP: таймер, шкала «Сияния» (убывание и момент близкого вознесения), прогресс чекпоинтов `N / M` (или ловушек `K / M`), счётчик собранных **колец** в заезде, баланс колец в хабе/экране итогов, экран прокачки (кнопки покупки уровней → `TryBuyUpgrade` → применение `IWingsFlightBridge.ApplyTuning` на следующем заезде или сразу). На выходе из `GameLoopState.Exit()` обязательно: `_saveLoad.Save()`, `_feature.Destroy()`, очистка каналов ввода (`Clear()`) и сброс презентеров (`ResetSession()`) — по канону 5.2 и 9, иначе на втором заходе будут баги «уже зарегистрирован» и ложные клики из меню.
5. Собираемые **колечки-нимбики на трассе**: визуально парящие/вращающиеся золотые кольца (вращение и парение визуала — дешёвая анимация без `Update()` в доменах, можно через аниматор/простой MonoBehaviour визуала). Триггер-подбор только от героя: по событию подбора система режима инкрементирует `CollectedRings`, публикует факт для HUD и звук/вспышку, кольцо скрывается/возвращается в пул. Расстановка колец по трассе — в конфиге/префабе трассы (точки можно генерировать вдоль сплайна чекпоинтов). **Кольца-валюта и «Сияние»-таймер не смешивать:** сияние пополняется за перезоны/победу по правилу сценария, кольца — валюта для апгрейдов.

### Этап 6.5. Диалоги с NPC и задания на гонки (timebox РОВНО 2 дня, только после того, как гонка стартует и заканчивается без диалогов)
**Не начинать до завершения Этапа 6.** Гонка уже должна запускаться кнопкой «Старт» в хабе/меню; диалог затем подключается к тому же входу в заезд (если диалог откатить — гонка остаётся целой).
- День 1: триггерная зона NPC + подсказка «E — поговорить», окно диалога (имя, текст реплики, 2–3 кнопки вариантов), блокировка управления персонажем на время разговора через механизм ввода режима (канон 6.5 — блокировка ввода по причине в сервисе ввода режима, не отключение Rigidbody).
- День 2: реплики Архангела, зависящие от фазы хаоса Рая (фразы из ГДД 4.5: «Сестра Хара…» → «Хара, быстрее!..» → табличка «НАЧАЛЬСТВО ЗАНЯТО», при возможности ангел-заменитель на фазе 4), выбор миссии/трассы из диалога и запуск заезда кнопкой «Принять задание / В путь».
- **Фолбэк на утро 3-го дня (жёсткая обрезка):** если цепочка «взял задание → отлетал гонку → вернулся → сдал Архангелу за награду» не собрана до конца — оставляем сокращённую петлю «диалог → старт заезда → награда сразу на финише». Не добавлять печатную машинку текста, озвучку и новых NPC-моделей, если они не работают уже сейчас.
- Реализация строго по канону:
  - Данные диалогов (узлы реплик, варианты ответов, условие показа по фазе хаоса/номеру задания) — ScriptableObject в `Data` (или JSON через `IConfigService`), тексты НЕ зашивать в MonoBehaviour NPC.
  - Пассивная модель диалога (`DialogueAggregate`/правила `DialogueRules`: текущая нода, доступные варианты, переход к следующей ноде по варианту ответа, выбор ноды по `ChaosRules.GetPhase`) в `Domains` с EditMode-тестом ветки переходов.
  - Окно диалога — `View → Presenter → InputChannel` (канон 8–9): кнопка ответа шлёт намерение в канал, сама View ничего не запускает.
  - Намерение «Принять задание» читает система режима `Menu`/Хаб и переводит игру в `GameLoadState` через `IChangeStateCommand` / `Schedule` (канон 5.3), передавая выбранную миссию в сессионном конфиге/сервисе режима (не плодить новые `GameStateId` на каждую гонку).
  - NPC-триггер в мире только публикует намерение взаимодействия; логика открытия окна и выбора ноды — в системах режима.

---

### Этап 7. Призраки («эффект потока») с версионностью трассы
1. Модель данных записи (классы в `Data` — только значения/ID, без ссылок на Unity-компоненты в сейве; для точек траектории хранить массивы чисел `px, py, pz, qx, qy, qz, qw` или `Vector3/Quaternion` в DTO для JSON):
   - `GhostTrackRecord`: `SchemaVersion`, `TrackId`, `TrackVersion` (int/строка версии раскладки трассы), `SpawnSlot` (индекс стартового слота, который занимал автор записи), `Duration` (время прохождения в секундах), `RecordedAtUtc`, массив ключевых кадров `{ Time, Pos, Rot }` (запись позиции/поворота с фиксированной частотой, например 10–20 Гц через накопленный игровой таймер в системе режима, не через `Update`).
   - Требования к трекам: если у подвинутого дерева/объекта изменилась раскладка — инкрементируется `TrackVersion` в конфиге трассы. Записи с другой `TrackVersion` или другой `TrackId` при выборе призраков **не берутся** (защита от прохождения сквозь новые деревья). Дополнительно отбрасывать повреждённые/обрезанные записи без финишного времени.
2. Хранение (паттерн Repository + Memento):
   - интерфейс `IGhostTrackRepository` в `Contracts` (методы сохранения записи, получения списка метаданных/записей по `TrackId` + `TrackVersion`), реализация в `Infrastructure` (или отдельном домене хранения) — сохраняет JSON-файлы в `Application.persistentDataPath/GhostTracks/<TrackId>/` через атомарную запись (временный файл → замена, как в разделе 11 канона).
   - при старте трассы `Race`/`Game` сохраняет лучший (или каждый) заезд игрока через репозиторий. При отсутствии реальных записей на трассе — **встроенный набор seed-записей (бандл/JSON в `Resources` или генерируемые на эталонной траектории)** с разным `Duration` (например лёгкий/средний/сложный темп), чтобы «поток» из 5–10 гонщиков гарантированно был на защите.
3. Подбор и рассадка призраков (`GhostSelectionService`):
   - вход: `TrackId`, `TrackVersion`, сложность (целевой диапазон времени финиша), общее число стартовых слотов трассы и список слотов, занятых живыми игроками (интерфейс `IMultiplayerSlotProvider` — для offline возвращает слот игрока/пустой список занятых; стык с модулем коллеги потом реализуется за этим интерфейсом без правки выбора призраков).
   - **ЖЁСТКОЕ ПРАВИЛО СЛОТ-В-СЛОТ (подтверждено пользователем 2026-12-30, НЕ нарушать):** каждая запись фантома неизменно привязана к `recordedSpawnSlotIndex` — слоту, из которого реально стартовал автор записи. Призрак ставится ТОЛЬКО в свой исходный слот и проигрывает траекторию дословно. **Никаких переносов записей в другие слоты, никаких смещений позиции и никаких затухающих блендов.** В одном слоте одновременно бежит максимум один призрак.
   - алгоритм выбора слотов и записей:
     1. Занятые живыми игроками мультиплеера слоты закрыты через `IMultiplayerSlotProvider`.
     2. Игроку назначается стартовый слот `playerSlot` по режиму конфига: `Fixed` (конкретный слот), `RoundRobin` (перебор слотов по кругу — идеально для накопления базы финишных забегов пользователя из РАЗНЫХ ворот!) или `Random` (случайный слот). В мультиплеере слот берётся от сетевой сессии, не случайно поверх чужого.
     3. Остаются свободные слоты (все слоты трассы минус слот игрока минус слоты живых мультиплееров). Для каждого свободного слота `s` отбираются записи строго с совпадающими `(trackId, trackVersion, landscapeVersion)` **И `recordedSpawnSlotIndex == s`** — т.е. записи ИМЕННО ЭТОГО СЛОТА. Из этого пула выбирается одна запись, максимально подходящая под выбранную сложность (близость `Duration` к целевому времени / диапазон), с дедупликацией `recordId` (одна и та же запись не берётся дважды в одну гонку).
     4. Слот `s`, в пуле которого нет ни одной подходящей финишной записи, **остаётся на старте ПУСТЫМ** (ни одного перенесённого призрака). Поэтому разнообразие стартов фантомов растёт прямо из разнообразия собственных стартов пользователя при накоплении базы: чем из большего числа слотов пользователь побежал до финиша, тем с большего числа ворот на старте появятся его призраки.
     5. Для защиты, если реальная база ещё тонкая в отдельных слотах: допускается генерация **синтетических эталонных записей, изначально построенных под конкретный слот `s`** (маршрут от стартовой точки слота `s` через чекпоинты `TrackDefinition` под целевое время сложности) и сохранённых с тем же `recordedSpawnSlotIndex = s`. Они хранятся в тех же правилах (свой слот, своя версия трассы) и проигрываются дословно — это тоже НЕ перенос чужого трека, а исходная траектория, рождённая для этого слота.
4. Воспроизведение и показ:
   - система призраков в фиче `Game` (обычная `ModeSystem`) считает время от старта фазы `Running`, находит два соседних ключевых кадра и делает интерполяцию `Vector3.Lerp` + `Quaternion.Slerp`; на `Time >= Duration` призрак доезжает до финиша и останавливается/исчезает по правилу заезда.
   - отображение призрака — отдельный визуальный префаб (можно простую модель крылатого персонажа с полупрозрачным материалом и цветной меткой), создаётся фабрикой через Zenject при входе в `Game` и уничтожается/возвращается в пул в `GameLoopState.Exit()` (ни одного призрака не должно остаться после выхода в меню). Призраки **не участвуют** в физических коллизиях с игроком (кинематика, отключённые триггеры столкновений — только визуал или лёгкий сенсор для будущего режима толкания).
5. Тесты EditMode: фильтрация треков по версии трассы и слотам; выбор свободных слотов при разных занятых слотах мультиплеера; интерполяция позиции в середине отрезка времени.

### Этап 8. Реальный ландшафт (кэш/бандл) и мета-цикл целостности
1. Ландшафт: использовать плагин пользователя, **не трогая его внутреннюю оптимизацию**. В `GameLoadState` сцена/сервис загрузки трассы и подготовки ландшафта выполняются под шторой `CurtainService`:
   - обязательно `await UniTask.NextFrame()` после поднятия шторы (канон 4 и 16 — иначе штора не отрисуется до фриза);
   - данные высот/текстур берутся из заранее прогретого кэша и/или отдельного бандла пользователя (подготовить заранее, не во время защиты);
   - тест обязателен: запуск игры **с отключённым интернетом** — трасса и ландшафт грузятся из кэша/бандла.
2. Целостный игровой цикл для защиты (проверять глазами каждый раз):
   `Boot (штора, конфиги, сейв) → Menu/Хаб Небес (фаза хаоса Рая по счётчику миссий, кошелёк валюты апгрейдов, выбор трассы/режима гонки и сложности, окно эволюции крыльев через TrySpend на том же домене) → GameLoad (штора, загрузка сцены, кэш ландшафта OWT, применение апгрейдов к рантайм-клону конфига контроллера, рассадка призраков в свободные слоты) → Countdown → Race (поток из ангелов-призраков, чекпоинты/перезоны, таймер + убывающее «Сияние» — впереди оба финала: финиш по чекпоинтам или вознесение при нуле сияния) → Finish/Ascension (награда валютой апгрейдов, +1 к CompletedMissions, сохранение сейва и записи трека игрока) → возврат в Хаб (хаб уже меняется в зависимости от накопленных миссий!) → покупка прокачки → следующий заезд (скорость/разгон ощутимо другие)`. Проверить повторный вход в заезд 2–3 раза подряд без ошибок и чёрного экрана.

### Этап 9. Подготовка к онлайн-защите 18 января
1. **Стенд показа — ПК** (сборка `.app` или запуск в Unity — выбрать стабильнее, но проверить отдельную сборку заранее). VR показывается **видеозаписью с экрана** (пользователь подтвердил).
2. Записать **бэкап-видео всего сценария защиты на ПК (2–3 минуты)** в идеальном проходе + видео VR и (если модуль коллеги стабилен) видео мультиплеера. Если на лайв-демо случится сбой — переключиться на видео без паники.
3. Мультиплеер коллеги подключать к защите **только если** на репетициях 16–17 января отрабатывает без сбоев несколько раз подряд и подключение не ломает стартовые слоты. Иначе на защите демонстрируем «эффект потока» призраков, а мультиплеер — коротким видео и рассказом про интерфейс стыка `IMultiplayerSlotProvider` (архитектурно показать независимость слоёв — плюс, а не минус).
4. Заполнить презентацию по шаблону преподавателя (9 слайдов, файл `Prezentatsia_shablon.pptx`; в проекте сохранена копия в `working files/Prezentatsia_shablon.pptx`, оригинал в `~/Downloads` не менять):
   - Слайд 2: «Тема: Разработка компьютерной игры TwinWings в жанре гонки с элементами парения / экшен-рейсинга (уточнить формулировку по ГДД)».
   - Слайд 4 «Цель и задачи»: цель — спроектировать масштабируемую модульную архитектуру игры с разделением слоёв и сменными сценариями гонок; задачи — базовые механики полёта/чекпоинтов, метамеханика валюты «святости» и прокачки крыльев, сохранение/загрузка прогресса и записей гонок, интеграция подгрузки реального ландшафта (с кэшем) и интерфейсов ввода ПК/VR.
   - Слайд 5 «Технологии» (только реальные!): Zenject — DI и жизненный цикл объектов/контекстов сцен; UniTask — асинхронная загрузка сцен/ландшафта под шторой без блокировки кадра; Newtonsoft Json (или фактический сериализатор) — сейв прогресса и записей треков призраков; Unity Input System + XR Interaction Toolkit — ввод ПК/VR (сверить, что реально используется в контроллере); собственный плагин подгрузки реального ландшафта с кэшированием. **VContainer и R3 из шаблона НЕ писать.**
   - Слайд 6 «Паттерны и подходы»: Dependency Injection (Zenject, инъекция в конструктор), State Machine (машина состояний Load/Loop + подмашина фаз гонки), MVP / Passive View (View–Presenter, каналы намерений), Command (межрежимные шаги смены состояния), Memento + Repository (запись/хранение треков призраков с версией трассы), Factory (фабрика фич/состояний/призраков), Observer / Event Bus (факты доменов через шины с очисткой кадра), Object Pool (если пул призраков/колечек реально сделан — иначе не заявлять), Strategy (стратегии правил режимов гонки), SOLID и слоистые `asmdef` со ссылками только вниз.
   - Слайд 7 «Выводы»: второй сценарий (прокачка/другой режим заезда) работает на существующих доменах без их изменения (проверка раздела 17 шаг 8); новые трассы/апгрейды/режимы гонки добавляются отдельными классами и конфигами; защита записей призраков версией трассы; EditMode-тесты покрывают правила, сейв, машину состояний и подбор призраков (показать зелёный Test Runner на скриншоте или лайв).
5. План репетиций: 12–15 января — текст и слайды, 16–17 января — репетиция с таймером и двойной прогон лайв-демо. Шаблон презентации заполняется ближе к результату, но скриншоты и схему слоёв копить сразу.

---

## 4. Как проверять компиляцию и тесты из терминала (macOS)

1. Сначала проверить путь к редактору:
   `ls "/Applications/Unity/Hub/Editor/"` → найти `6000.3.14f1` (или другую версию из `ProjectSettings/ProjectVersion.txt`).
   Бинарник: `/Applications/Unity/Hub/Editor/6000.3.14f1/Unity.app/Contents/MacOS/Unity`.
2. Если Unity Editor с проектом **запущен**, batchmode-команды по тому же проекту **не запускать** (блокировка `Temp/UnityLockfile` и конфликт Library). Попросить пользователя переключиться в Unity и прислать ошибки Console либо выполнить действия меню в открытом редакторе.
3. Если редактор **закрыт**, компиляция и EditMode-тесты из терминала:
   ```bash
   UNITY="/Applications/Unity/Hub/Editor/6000.3.14f1/Unity.app/Contents/MacOS/Unity"
   PROJ="/Users/jaygaura/Documents/UNITY/OTUS-Diploma-Work"
   "$UNITY" -batchmode -nographics -projectPath "$PROJ" -quit -logFile /tmp/tw_compile.log
   tail -n 60 /tmp/tw_compile.log
   ```
   Тесты EditMode (при закрытом редакторе, без `-quit`, т.к. `-runTests` завершает процесс сам):
   ```bash
   "$UNITY" -batchmode -projectPath "$PROJ" -runTests -testPlatform EditMode \
     -testResults /tmp/tw_editmode_results.xml -logFile /tmp/tw_tests.log
   ```
   Внимание: полный импорт проекта с VR/PICO и ландшафтом в batchmode может занять несколько минут — ставить увеличенный таймаут (до 600 с).

---

## 5. Типичные ошибки (чего не повторять — по разделу 16 канона и Unity)
- Запуск `deploy.ps1` поверх проекта или копирование файлов из `templates/ecs/proto/` → компиляция упадёт на отсутствующем `LeoECS Proto` и `__ECS_REFS__`.
- Перезапись `EditorBuildSettings.scenes` в `ArchitectureSetup.cs` → пропадут старые сцены проекта из Build Settings (перед патчем не запускать меню).
- Ожидание, что `Assembly-CSharp` увидит новые сборки с `autoReferenced: false` → ошибка `CS0246` в bridge-компоненте. Решение задано: `TwinWings.Contracts` имеет `autoReferenced: true`, остальные сборки видят контракты через свои `references`.
- Ссылка из `TwinWings.Modes` напрямую на класс инфраструктуры вместо интерфейса `Contracts` → нарушение канона и лишняя связанность.
- Вызов тяжёлой загрузки ландшафта в том же кадре, где поднята штора, без `await UniTask.NextFrame()` → фриз вместо экрана загрузки.
- Отсутствие очистки каналов ввода и `ResetSession()` у презентеров в `GameLoopState.Exit()` → на втором заходе в гонку преследуют ошибки подписок и фантомные клики.
- Публикация факта на позднем этапе и чтение на более раннем (`Домены` читает то, что пишут в `Показ`) → факт виден только со следующего кадра или никогда. Факты идут строго вперёд по `FrameStage`: `Input(100) → Gateway(200) → Domains(300) → Scenario(400) → Presentation(500) → EndOfFrame(900) → Cleanup(1000)` (имена констант сверить в `Core/FrameStage.cs`).
- Исключения в конструкторах сервисов и `[Inject] Construct` → обрыв инъекции всей сцены Zenject («пустые» ссылки без явной ошибки). Проверки и загрузку делать в `BootstrapState` / явных методах с логами.
- Появление `Missing script` → MonoBehaviour сохранён в файле с другим именем. Один файл = один MonoBehaviour = одинаковые имена.

---

## 6. Календарь до защиты 18 января 2027 (старт — 29 декабря 2026)
- **29–31 декабря:** Этапы 0–2. Коммит текущих asmdef-переносов плагинов, раскладка каркаса `Assets/Code` (`TwinWings`, без внешнего ECS), патч `ArchitectureSetup.cs`, ноль ошибок компиляции. Цель на 31 декабря: чистая компиляция каркаса рядом со старым проектом.
- **1–3 января:** Этап 3 (Boot/Menu/Game + шторы, шаблонные EditMode-тесты зелёные) → Этап 4 (домены «Сияние» + валюта + апгрейды моторики, сейв) → Этап 5 (мосты к `Character.Runtime` и OWT, рантайм-клон `BallCharacterConfig`). Цель: хаб/меню и кнопка «Старт» переводят в сцену трассы с твоим реальным контроллером.
- **4–6 января:** Этап 6 (фазы Countdown → Running → Finish, чекпоинты/перезоны, таймер сияния, HUD, возвращение в хаб) → Этап 7-старт (запись трека игрока, версионность трассы, базовое воспроизведение призраков).
- **7–8 января:** Этап 6.5 диалоги (ровно 2 дня, на утро 9 января жёсткий фолбэк/обрезка по правилам этапа). Если диалоги отстают, они не блокируют Этап 7.
- **9–11 января:** Этап 7-доводка (подбор призраков в свободные слоты, сложность по времени финиша, 5–10 призраков) + Этап 8 (предпрогретый кэш/бандл OWT под шторой, фаза хаоса Рая в хабе по счётчику миссий, проверка полного цикла и работы без интернета).
- **12–13 января:** буфер на непредвиденное (оптимизация, стабилизация, геймпад/VR-видео), заморозка фич. Далее ТОЛЬКО багфиксы и полировка.
- **14–15 января:** ПК-сборка и её прогон, запись бэкап-видео полного демо и VR-видео, презентация по шаблону OTUS (9 слайдов), текст доклада 5–7 минут.
- **16–17 января:** две репетиции с таймером (доклад + живое демо + ответы), проверка стабильности мультиплеера коллеги (подключать лайв только при устойчивой работе), финальные багфиксы критичных багов.
- **18 января:** онлайн-защита на ПК, VR и резервный проход — видеозаписями.
