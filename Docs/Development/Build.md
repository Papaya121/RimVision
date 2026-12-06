# Сборка, установка и ресурсы

[Документация](../README.md) · [Репозиторий](../../README.md)

Команды ниже выполняются из корня репозитория.

## Готовые моды

До сборки для 1.7 в репозитории хранятся пакеты предыдущей версии. Результаты упаковки находятся в `Builds/RimVision`, `Builds/RimVision-Multiplayer-Compat`, `Builds/RimVision-Mod-Compatibility` и `Builds/RimVision-ThirdPerson`. Для установки скопируйте нужную папку в `RimWorld/Mods`. Аддоны включаются после основного мода. Основной мод требует Harmony; Multiplayer-аддон также требует Multiplayer.

## Сборка без Unity Editor

Нужны Windows, .NET SDK 10 с поддержкой `net10.0`, PowerShell 7.2+, установленный RimWorld и Harmony. Для Multiplayer-аддона также нужен установленный Multiplayer. DLL игры читаются из установки RimWorld и не входят в репозиторий.

Укажите в `RimWorldPath.txt` рядом с `Build.ps1` абсолютный путь к папке RimWorld, где находится `Assembly-CSharp.dll`. Запишите путь одной строкой без кавычек. Файл локальный и исключён из Git. Параметр `-GameRoot` переопределяет этот путь для одного запуска сборки.

Для запуска двойным щелчком используйте `Build.bat`. Он запускает `Build.ps1` и оставляет окно с результатом открытым. Параметры также можно передавать батке, например `Build.bat -Mod Core`.

Локальная `start.bat` собирает ядро, Compatibility и Third Person, устанавливает их в папку `Mods` выбранной игры и после успешной установки запускает RimWorld. При ошибке сборки или установки игра не запускается. Перед запуском закройте уже открытый RimWorld. Батка исключена из Git. Предыдущие установленные папки сохраняются в `RimWorld/RimVisionBackups`, существующие `PublishedFileId.txt` сохраняются при установке. Другие моды в игре не затрагиваются. Используется готовый shader bundle; изменённые шейдеры сначала соберите через `BuildShaders.local.bat`.

```powershell
pwsh -File ./Build.ps1
pwsh -File ./Build.ps1 -Mod Core
```

`-Mod` также принимает `Multiplayer`, `Compatibility`, `ThirdPerson`. Путь к Harmony и Multiplayer можно передать через `-HarmonyPath` и `-MultiplayerRoot`. Сборщик использует локальный `.dotnet/dotnet.exe` при наличии, иначе берёт `dotnet` из `PATH`. Параметр `-DotNet` позволяет явно выбрать исполняемый файл SDK.

По умолчанию собираются ядро, Compatibility и Third Person. Для подключения Multiplayer передайте `-Mod Multiplayer -MultiplayerRoot <каталог версии 1.7>`. Внутри этого каталога ожидается `Assemblies/0MultiplayerAPI.dll`. Параметр `-Mod All` явно включает все четыре пакета. Сборщик ищет Harmony и Multiplayer для версии 1.7 в Mods и в Workshop той же библиотеки Steam. Параметры `-HarmonyPath` и `-MultiplayerRoot` имеют приоритет.

`Version.txt` задаёт первую строку описания основного мода и Multiplayer-аддона на английском и русском языках. Запишите нужную версию одной строкой, включая `v`, если он нужен, и пересоберите моды. Значение переносится в описания собранных пакетов; русское описание Multiplayer получает его из ресурса DLL.

Скрипт компилирует DLL, копирует ресурсы, генерирует прежние LOD только в staging, добавляет API-документацию и создаёт папки модов и ZIP в `Builds`. DLL в папке `Assemblies` пакета берутся из текущей компиляции. Зависимые аддоны компилируются с актуальным основным проектом и содержат свои сборки. Предыдущие выбранные сборки сохраняются в `Builds/.previous`. При ошибке staging остаётся для разбора. Установка выполняется через `start.bat`, параметр `-Install` у `Build.ps1` либо вручную.

Отдельная компиляция без упаковки:

Проекты в `Source` также читают `RimWorldPath.txt`. Для разового переопределения передайте `-p:GameRoot`. При прямом вызове `dotnet build` укажите `-p:HarmonyPath='путь/0Harmony.dll'`, если Harmony находится в Workshop, и `-p:MultiplayerRoot='путь/папка-с-Assemblies'` для Multiplayer-проекта, если он находится вне `RimWorld/Mods/Multiplayer`.

```powershell
dotnet build Source/RimVision/RimVision.csproj -c Release
```

### Шейдеры

Для обычной сборки используются готовые пакеты из `Mods/RimVision/ShaderBundles`. RimWorld 1.7 использует `rim3d-shaders` на Windows и `rim3d-shaders-linux` на Linux и macOS, поскольку Waylith читает модули SPIR‑V. `Build.ps1` проверяет и копирует все три готовых пакета, включая `rim3d-shaders-macos`, без запуска Unity Editor. Шейдеры GLSL и их ShaderDef попадают в архив из `Mods/RimVision`.

`BuildShaders.ps1` без параметров последовательно собирает Windows, Linux и macOS через Unity 2022.3.35f1; `-Platform` позволяет выбрать одну платформу. Такой же режим по умолчанию использует локальный `BuildShaders.local.bat`. В Unity должны быть установлены соответствующие модули Windows/Linux/Mac Build Support. Скрипт явно включает Direct3D11/OpenGLCore/Vulkan для Windows, OpenGLCore/Vulkan для Linux и Metal/OpenGLCore для macOS. Если редактор не выбрал запрошенную платформу или компиляция завершилась с ошибкой, готовый пакет не заменяется. Загрузка и проверка количества Shader-объектов выполняются только при совпадении платформы пакета с платформой редактора; проверка кросс-сборки не подтверждает работу на целевой ОС.

```powershell
pwsh -File ./BuildShaders.ps1 -Platform Windows
pwsh -File ./BuildShaders.ps1 -Platform Linux
pwsh -File ./BuildShaders.ps1 -Platform macOS
```

Другой путь редактора задаётся через `-UnityEditor 'путь/Editor/Unity.exe'`. Затем запустите `Build.bat` для упаковки. Служебный проект, кэш, логи и предыдущие версии пакетов находятся в исключённой из Git `.shader-build`. Исходники в `Shaders` сами по себе не меняют готовые пакеты. Старый Windows bundle сохраняется до явной успешной пересборки. Изменения общих шейдеров нужно собирать для всех трёх платформ. Существующая локальная `BuildShaders.local.bat` вызывает тот же сборщик через локальную PowerShell-обёртку.

## Blender и модели

Инструкции: [руководство Blender-плагина](../../Tools/Blender/README.md). Упаковка: `python Tools/Blender/package.py`; для Blender Extensions –  с `--extension`. Скрипты генерации моделей в `Tools/Models` изменяют `Mods/RimVision/OptionalContent`. Генератор `GenerateSimpleProps.py` читает Defs из установленной игры; переменная `RIMWORLD_DATA` задаёт путь к `RimWorld/Data`.
