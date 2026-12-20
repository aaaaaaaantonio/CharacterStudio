# CharacterStudio

Редактор внешности и процедурная анимация лица для персонажей UMA Human 3.0. Форму лица можно менять во время игры. Моргание, взгляд, эмоции и артикуляция накладываются поверх сохранённых черт.

## Подключение

1. Подготовьте проект с UMA и настроенным индексом ресурсов. Проверенная конфигурация — Unity 6000.7.1f1, URP 17.7.0 и UMA 3.1.7.
2. Скопируйте [Runtime](Unity/Assets/CharacterStudio/Runtime) вместе с метаданными Unity в `Assets/CharacterStudio/`. Подключите свои пресеты и настройте [CharacterEditor](Unity/Assets/CharacterStudio/README.md#подключение).
3. Для вызова из игры используйте [StudioHost](Unity/Assets/CharacterStudio/README.md#открытие-из-игры). Для проверки взгляда и мимики двух персонажей можно отдельно подключить [демо разговора](Unity/Assets/Demos/Conversation/README.md).

[Руководство и тесты](Unity/Assets/CharacterStudio/README.md) · [План развития редактора](Unity/Assets/CharacterStudio/ROADMAP.md)

Ветка `codex/character-studio` содержит исходники для подключения к проекту Unity. Рабочие сборки, сцены игры, модели и голоса остаются у разработчика. В локальной среде команды запуска и проверки описаны в `README.local.md`.

## Основа UMA

Репозиторий создан как форк [umasteeringgroup/UMA](https://github.com/umasteeringgroup/UMA). [Исходное описание UMA](README-UMA.md) относится к версии в дереве форка. Условия использования ядра и ресурсов приведены в `LICENSE` и `UMAProject/Assets/UMA/CONTENT_LICENSE.md`.
