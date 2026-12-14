# Окружение MR Dartz

Проверено 9 декабря 2026 года. Проект открыт из `D:\Projects\UnityProjects\MR_Dartz`. Для реализации использованы сцены, префабы и код из соседнего проекта `darts`. В `MR_Dartz` добавлены выбор способа разметки столика и физика контакта острия.

| Компонент | Версия или настройка |
| --- | --- |
| Unity | 6.3 LTS, `6000.3.8f1`, Windows Standalone Build Support |
| Unity MCP | MCP for Unity `10.3.0`, локальный stdio-мост |
| XR | Unity OpenXR `1.19.0`, XR Plug-in Management `4.7.0`, Meta XR Core SDK `209.0.0` |
| Дополнительные XR-пакеты | XR Core Utils `2.6.0`, XR Hands `1.9.0`, Legacy Input Helpers `3.0.1` |
| Рендеринг и ввод | URP `17.3.0`, Direct3D 11, линейное цветовое пространство, Input System `1.18.0` |
| Windows Player | x64, Mono, автоматическая инициализация OpenXR |
| OpenXR | Один `OpenXRLoader` для Standalone. Включены `MetaXRFeature`, `OculusTouchControllerProfile` и `MetaQuestTouchPlusControllerProfile`. В Meta XR включён Passthrough Supported и выбран Contextual Passthrough для системного экрана загрузки. |
| ПК | Windows 10 Pro `19045`, NVIDIA GeForce RTX 3060 |
| Meta Horizon Link | Приложение и runtime `210.0.0.139.541` по манифестам. В журнале OpenXR runtime `1.210.0`. |
| Шлемы | При тесте активная сессия Link отсутствовала. Версия Horizon OS и актуальные настройки Link ожидают проверки. |

На новом ПК откройте проект в Unity `6000.3.8f1`. При первом импорте Unity Package Manager загружает зафиксированные в `Packages/manifest.json` и `Packages/packages-lock.json` версии из Unity Registry и OpenUPM. Оба файла должны входить в коммит при изменении зависимостей. Для сборки APK на Quest установите Android Build Support вместе с Android SDK & NDK Tools и OpenJDK для этой версии Unity. Meta XR Core `209.0.0` проверяет наличие Android SDK и при запуске редактора в Windows. Если модуль отсутствует, закройте окно Android SDK not Found, чтобы продолжить импорт проекта.

Рекомендуемая Meta конфигурация сцены использует OpenXR, Meta XR Feature, прозрачный фон камеры и слой passthrough. Для Link нужны Developer Runtime Features и Passthrough over Meta Quest Link в приложении Meta Horizon Link. Meta описывает сценарий запуска из Unity Editor. Приёмка Windows Player проводится на отдельном EXE. [Настройка passthrough](https://developers.meta.com/vr/documentation/unity/unity-passthrough-tutorial/) · [Passthrough over Link](https://developers.meta.com/vr/documentation/unity/unity-passthrough-use-over-link/) · [Совместимость Unity и OpenXR](https://developers.meta.com/vr/documentation/unity/unity-and-openxr-compatibility/)

## Расположение реализации

| Путь в проекте | Содержимое |
| --- | --- |
| `Assets/Scenes/MR_Compatibility.unity` | Диагностика комнаты, головы, контроллеров, grip и trigger |
| `Assets/Scenes/DartsMR.unity` | Разметка, мировое меню и тренировочная сцена |
| `Assets/DartsMR/Scripts` | Трекинг, калибровка, геометрия, бросок, столкновения и проверки |
| `Assets/DartsMR/Prefabs` | Префабы комнаты и дротика. Коллайдеры, визуал, GripPoint и TipPoint редактируются отдельно. |
| `Assets/DartsMR/Settings` | Настройки размеров мишени и параметров броска |
| `Assets/Editor/MRDartzConnect.cs` | Подключение проекта к локальному Unity MCP |

Диаметр мишени 451 мм. Центр по умолчанию в 1,73 м над уровнем пола. Линия броска в 2,37 м от лицевой плоскости. Радиусы внешних границ double и triple составляют 170 и 107,4 мм. Геометрия игровой зоны использует единый набор размеров. [WDF Playing and Tournament Rules, §§ 4.01 и 6.01–6.02](https://site.dartswdf.com/wp-content/uploads/2020/05/2018-02-28_WDF_Playing_and_Tournament_Rules_rev20.pdf#page=6)
