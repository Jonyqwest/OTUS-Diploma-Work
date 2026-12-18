# Kimi Blender MCP Bridge

Локальный мост между Kimi и Blender. Проверен с Blender 3.0.0 / Python 3.9.7 и MCP Python SDK 2.3.0.

## Состав

- `server/kimi_blender_mcp/` — MCP-сервер и авторизованный JSON Lines TCP-транспорт.
- `blender_addon/kimi_bridge.py` — аддон Blender, выполняющий команды в главном потоке через `bpy.app.timers`.
- `tests/` — тесты протокола, MCP-клиента и реального Blender.
- `dist/kimi_bridge_addon.zip` — устанавливаемый архив аддона.

MCP-сервер слушает только `127.0.0.1:8765`. При каждом запуске он создаёт новый токен и записывает его в `runtime/connection.json` с правами только для текущего пользователя. Внешние подключения не принимаются.

## Быстрый запуск без установки аддона

1. Запусти **новую сессию Kimi** в корне этого проекта. Конфигурация уже записана в `../.kimi-code/mcp.json`; текущая сессия новые MCP-инструменты не получит.
2. Открой Blender и сохрани рабочий `.blend` перед командами, изменяющими сцену.
3. В Blender перейди в **Scripting**, открой файл `blender_addon/kimi_bridge.py` и нажми **Run Script**.
4. В 3D View нажми **N → Kimi Bridge → Connect**.
5. Статус должен измениться на **Connected**. Если сервер ещё не запущен, аддон будет автоматически повторять подключение каждые две секунды.

При запуске исходного файла путь к `runtime/connection.json` определяется автоматически.

## Установка как аддон

1. В Blender выбери **Edit → Preferences → Add-ons → Install**.
2. Выбери `dist/kimi_bridge_addon.zip`, включи **Kimi Local MCP Bridge**.
3. Открой **N → Kimi Bridge**.
4. В поле **Connection file** укажи абсолютный путь:

   `/Users/jaygaura/Documents/UNITY/OTUS-Diploma-Work/blender-mcp-bridge/runtime/connection.json`

5. Нажми **Connect**.

## Доступные MCP-инструменты

- `blender_status` — состояние соединения.
- `blender_scene_info` — сцена, режим, выделение и количество объектов.
- `blender_list_objects` — список объектов и компактные параметры.
- `blender_get_object` — модификаторы, группы вершин, меш или кости.
- `blender_set_selection` — выделение по точным именам.
- `blender_create_humanoid` — базовый A-pose Armature с 20 костями.
- `blender_parent_automatic_weights` — привязка меша через Automatic Weights.
- `blender_rotate_pose_bone` — поворот Pose Bone в градусах.
- `blender_reset_pose` — сброс позы.
- `blender_execute_python` — произвольный Python, только при явном разрешении.

Созданный скелет является стартовой заготовкой. Перед Automatic Weights суставы нужно выровнять по конкретной модели в **Edit Mode**. Операция привязки по умолчанию применяет Rotation & Scale меша и изменяет его parent/modifiers.

## Произвольный Python

По умолчанию отключён. Включение **Allow Python execution** даёт MCP полный доступ к Python-процессу Blender и локальным файлам, доступным текущему пользователю. Включай только на время необходимой операции и оставляй подтверждения вызовов высокорисковых инструментов.

## Проверка

```bash
.venv/bin/python -m unittest discover -s tests -p 'test_*.py'
.venv/bin/python tests/mcp_client_smoke.py
"/Applications/Blender.app/Contents/MacOS/Blender" --background --factory-startup --python-exit-code 1 --python tests/blender_addon_smoke.py
"/Applications/Blender.app/Contents/MacOS/Blender" --background --factory-startup --python-exit-code 1 --python tests/blender_network_smoke.py
```

## Диагностика

- **Disconnected / Reconnecting:** открой новую сессию Kimi, чтобы MCP-сервер запустился, затем нажми Connect в Blender.
- **Authentication failed:** проверь, что указан актуальный `runtime/connection.json`; токен меняется при перезапуске сервера.
- **Address already in use:** другой процесс занимает порт 8765. Заверши его либо задай `KIMI_BLENDER_PORT` в конфигурации MCP.
- **Automatic Weights failed:** проверь масштаб, непересекающуюся геометрию, закрытость меша и расположение суставов; для проблемных участков используй ручной Weight Paint.

Версия 0.1.0: один активный Blender-клиент, без передачи скриншотов и без интерактивного Weight Paint.
