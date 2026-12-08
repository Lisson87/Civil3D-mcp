<div align="center">

  <img src="./image/civil3d_dynamic_mcp_blueprint/dffc9d11-a9c7-4794-bf73-ff1a39c72e3a.jpg" alt="Civil3D-MCP dynamic blueprint" width="420" />

  <h1>Civil3D-MCP Server</h1>

  <p><strong>Подключите Claude, Cursor, Cline и другие MCP-клиенты напрямую к открытому чертежу Autodesk Civil 3D.</strong></p>
  <p>MCP-сервер на Node.js + нативный плагин Civil 3D + автоматизация работ: черчение, площадки, гидрология, выпуск листов, контроль качества, общие данные.</p>

  [![Node.js](https://img.shields.io/badge/Node.js-18%2B-339933?logo=nodedotjs&logoColor=white)](https://nodejs.org)
  [![TypeScript](https://img.shields.io/badge/TypeScript-5.8-3178C6?logo=typescript&logoColor=white)](https://www.typescriptlang.org)
  [![License: MIT](https://img.shields.io/badge/License-MIT-blue.svg)](./LICENSE)
  [![MCP SDK](https://img.shields.io/badge/MCP%20SDK-1.29-blueviolet)](https://modelcontextprotocol.io)
  [![Civil 3D](https://img.shields.io/badge/Civil%203D-2026-0696D7?logo=autodesk&logoColor=white)](https://www.autodesk.com/products/civil-3d)
  [![Issues](https://img.shields.io/github/issues/Lisson87/Civil3D-mcp)](https://github.com/Lisson87/Civil3D-mcp/issues)

  <p>
    <a href="#быстрый-старт">Быстрый старт</a> •
    <a href="#что-изменено-по-сравнению-с-оригиналом">Что изменено</a> •
    <a href="#установка">Установка</a> •
    <a href="#переменные-окружения">Переменные окружения</a> •
    <a href="./README.en.md">English version</a>
  </p>

</div>

---

## Что это

**Civil3D-MCP** связывает ИИ-ассистентов (Claude, Cline, Cursor и другие) с **живым, открытым чертежом Civil 3D** по протоколу [Model Context Protocol](https://modelcontextprotocol.io). Передайте ассистенту задание — он прочитает чертёж, выполнит расчёты и внесёт изменения в реальном времени.

```text
MCP-клиент  <-- stdio ----------->  civil3d-mcp (Node.js)
HTTP-клиент <-- HTTP :3000 ------>  civil3d-mcp (Node.js)
civil3d-mcp <-- JSON-RPC/TCP :8080 --> Civil3DMcpPlugin.dll --> Civil 3D 2026 API
```

Здесь лежит **MCP-сервер** (TypeScript). Для работы также нужен **.NET-плагин Civil 3D** — см. [Установка](#установка).

---

## Этот форк

| | |
|---|---|
| **Оригинал** | [Sacred-G/Civil3D-mcp](https://github.com/Sacred-G/Civil3D-mcp) |
| **База форка** | ветка `main`, коммит [`9e437a3`](https://github.com/Sacred-G/Civil3D-mcp/commit/9e437a3) — «Merge pull request #5 from Sacred-G/phase2-http-bridge-fix» |
| **Версия на момент ответвления** | `1.2.1` (`package.json`) |
| **Что добавлено** | инструменты черчения и правки чертежа: сущности, слои, штриховки, блоки, выделение, трансформации, аудит, пакетные операции |

Форк не меняет архитектуру и контракты оригинала: те же домены, тот же JSON-RPC, та же политика подтверждений. Добавлены новые домены и действия, расширены ответы существующих.

---

## Что изменено по сравнению с оригиналом

### Чтение чертежа

- `civil3d_entity get` возвращает **габариты** (`extents`), **вершины полилиний** (до 100), параметры вставки блока (`blockName`, `x/y/z`, `rotationDeg`, `scaleX/Y/Z`) и параметры эллипса. Раньше был доступен только тип и слой.
- `civil3d_audit run` — проверка чертежа: дубликаты, нулевые линии, незамкнутые контуры, объекты на слое `0`, выбросы высоты текста, некорректные штриховки. Сводка по типам и слоям с габаритами.

### Новые домены

| Инструмент | Действия |
|---|---|
| `civil3d_entity` | `list`, `get`, `erase`, `set_properties` |
| `civil3d_layer` | `list`, `create`, `set_current`, `set_properties`, `rename`, `delete`, `move_entities` |
| `civil3d_hatch` | `create`, `update` |
| `civil3d_geometry` | `create_line_segment`, `create_polyline`, `create_3dpolyline`, `create_text`, `create_mtext`, `create_circle`, `create_arc`, `create_ellipse`, `create_spline`, `create_polygon`, `create_rectangle`, `create_point`, `create_region`, `create_dimension`, `cogo_*` |
| `civil3d_block` | `list`, `insert`, `explode`, `attributes`, `set_attribute`, `create_from_objects`, `redefine`, `wblock` |
| `civil3d_external` | `xref_attach`, `list_xrefs`, `image_attach` |
| `civil3d_sheet` | `layout_list`, `layout_create`, `layout_copy`, `viewport_create` |
| `civil3d_utility` | `match_properties`, `linetype_list`, `linetype_load`, `linetype_create`, `layer_isolate`, `layer_show_all`, `measure`, `overkill`, `purge`, `dxf_out` |
| `civil3d_solid` | `create_box`, `create_cylinder`, `create_sphere`, `create_torus`, `create_wedge`, `create_pyramid`, `extrude`, `revolve`, `sweep`, `loft`, `boolean`, `mass_properties` |
| `civil3d_selection` | `select` (окно/пересечение, фильтры по типу и слою) |
| `civil3d_edit` | `move`, `copy`, `rotate`, `scale`, `mirror`, `offset`, `trim`, `extend`, `fillet`, `chamfer`, `join`, `array`, `polyline` |
| `civil3d_annotation` | `list_styles`, `create_dimension_style`, `update_dimension_style`, `set_current_dimension_style`, `dimension_linear`, `dimension_angular`, `dimension_diameter`, `mleader`, `text_style_list`, `text_style_create`, `text_style_update`, `text_style_set_current`, `mtext_edit` |
| `civil3d_audit` | `run` |

### Правка и аннотации

- **Подрезка и удлинение** (`trim`, `extend`) — линии и открытые полилинии; точка `pickX/pickY` задаёт удаляемую или продлеваемую сторону, у полилинии при вырезании середины остаются две части.
- **Скругление и фаска** (`fillet`, `chamfer`) — между двумя линиями, с указанием точек выбора стороны.
- **Соединение** (`join`) — линии и дуги в одну полилинию (дуги сохраняются как bulge-сегменты).
- **Массив** (`array`) — прямоугольный (`rows`/`columns`/`rowSpacing`/`columnSpacing`) и круговой (`centerX`/`centerY`/`count`/`totalAngleDeg`).
- **Стили размеров** — `create_dimension_style` задаёт `textHeight`, `arrowSize`, `scale`, `decimals`, `linearFactor`, `suppressTrailingZeros`. Для чертежа в метрах с подписями в мм ставьте `linearFactor: 1000` — это заменяет ручную подмену текста.
- **Размеры** — `dimension_linear` (без `rotationDeg` — выровненный), `dimension_angular` (`mode: point3` или `lines`), `dimension_diameter` (по handle окружности/дуги).
- **Выноски** — `mleader`: текст, точка стрелки и точка текста.
- **Вершины полилинии** — `polyline` в `civil3d_edit`: `list_vertices`, `set_vertex`, `add_vertex`, `delete_vertex`, `set_bulge`, `set_width`, `set_closed`.
- **Стили текста** — `text_style_list`, `text_style_create`, `text_style_update`, `text_style_set_current` (`textSize`, `xScale`, SHX `fileName`, `bigFontFileName`, `isVertical`).
- **MText** — `mtext_edit`: содержимое, ширина, высота, поворот, привязка 1–9, стиль.
- **Новые примитивы** — `create_ellipse`, `create_spline` (только открытый), `create_polygon` (`sides`, `inscribed`), `create_rectangle`, `create_point`, `create_region` (область из замкнутых кривых).

Ограничение версии: `trim`/`extend` работают с `LINE` и открытыми `POLYLINE` (только прямые сегменты); `fillet`/`chamfer` — с `LINE` и терминальным сегментом `POLYLINE`; `boundary` по точке не реализован (в API нет `TraceBoundary`) — вместо него `create_region` по готовым замкнутым кривым.

### Подложки, листы и утилиты

- **Внешние данные** — `xref_attach` (DWG-ссылка с масштабом и поворотом), `list_xrefs` (статус и путь), `image_attach` (PNG/JPG/BMP/TIF с масштабом и поворотом).
- **Листы** — `layout_list`, `layout_create`, `layout_copy`, `viewport_create` (положение, размер, `viewCenter`, `scale`, `locked`).
- **Печать** — `page_setup` (устройство, формат, единицы, поворот, область печати), `plot_to_pdf` (один лист в PDF), `publish_pdf` (несколько листов, по файлу на лист). `dryRun: true` проверяет настройки через `PlotInfoValidator` без создания файла.
- **Блоки** — `create_from_objects` (определение из выделенных объектов), `redefine` (переопределение содержимого), `wblock` (запись выделенного в отдельный DWG).
- **Свойства и слои** — `match_properties` с образца (цвет, тип линии, вес, масштаб, опционально слой), `linetype_list`/`linetype_load`/`linetype_create` (штриховые и осевые), `layer_isolate`, `layer_show_all`.
- **Измерения и очистка** — `measure` (длина, площадь, периметр/окружность), `overkill` (удаление дубликатов линий и окружностей), `purge` (неиспользуемые слои, типы линий, стили, блоки), `dxf_out` (экспорт всего чертежа в DXF).

Все файловые пути проходят проверку корней `CIVIL3D_FILE_ROOTS` / `CIVIL3D_IMPORT_ROOTS` / `CIVIL3D_EXPORT_ROOTS` и списка расширений.

Пока не реализовано: PDF-подложки и обрезка подложек (`clip`), импорт DXF участка, масштаб аннотаций, сохранённые виды и зум. Печать сделана по одному PDF на лист: `publish_pdf` не собирает многостраничный PDF (для этого нужен отдельный проход через `Publisher` и DSD-файл).

Примитивы: `createCircle`, `createArc` (в градусах), `createDimension` (выровненный, повёрнутый, радиальный, с переопределением текста), `createLineSegment`.

### Пакетные операции

`civil3d_drawing` получил действия `begin_batch`, `commit_batch`, `rollback_batch`, `get_batch_status`. Внутри пакета все изменения идут в одной транзакции: `rollback` отменяет всю пачку целиком, `commit` фиксирует одним действием. Защита: второй пакет не открывается (`CIVIL3D.BATCH_ACTIVE`), чужой чертёж — `CIVIL3D.CONFLICT`, зависший пакет старше 10 минут — `CIVIL3D.BATCH_EXPIRED`.

### Удаление и ответы

- `erase` принимает не только список `handles`, но и фильтры `filterType`, `filterLayer`, окно `windowX1…windowY2` с `crossing` — можно удалить всё, что попало в область, без перечисления handle.
- `erase` и `explode` по умолчанию отвечают компактно: количество, первые 10 handle, `truncated`, `firstHandle`/`lastHandle`. Полный список — по `verbose: true`.

### Слои

Несуществующий слой теперь **создаётся** вместо молчаливого отката на текущий: раньше объекты могли уехать не на тот слой без предупреждения.

### Стабильность и диагностика

- Политика подтверждений использует лёгкую `getDrawingIdentity` вместо `getDrawingInfo` — убраны зависания при проверке отпечатка чертежа.
- Зависшая операция дольше 120 секунд блокирует очередь с ошибкой `CIVIL3D.HOST_BUSY` вместо бесконечного ожидания.
- `civil3d_health` отдаёт `pluginBuildUtc` и `operationStuck` — видно, какая сборка плагина загружена и не залипла ли операция.

### Схемы и тесты

- Добавлен тест валидности входных схем: некорректная JSON Schema (например, `z.tuple`, превращающийся в `items: []`) теперь ловится до публикации инструмента.
- Исправлен перечисляемый параметр `method` у `sample_elevations`, заменены `z.tuple` в доменах участков и сечений.
- Восстановлены экспозиции-алиасы геометрии, потерянные при рефакторинге.

---

## Быстрый старт

Кратчайший путь от клонирования до связки Claude + Civil 3D на Windows.

Для Claude Desktop проще всего установить готовый `.mcpb`:

1. **Settings → Extensions → Advanced settings → Install Extension**.
2. Выберите `civil3d-mcp-<версия>.mcpb`; порты `8080` и `3000` оставьте по умолчанию, если локально они свободны.
3. Откройте Civil 3D и загрузите плагин через `NETLOAD` или Startup Suite в `APPLOAD`.
4. Попросите ассистента выполнить `civil3d_health`.

Расширение ставит только Node-сервер и его зависимости — нативный плагин Autodesk оно не устанавливает. Собрать `.mcpb` (и совместимый `.dxt`) можно командой:

```powershell
npm install
npm run package:claude
```

Установка из исходников:

1. Клонируйте и соберите Node-часть:

   ```bash
   git clone https://github.com/Lisson87/Civil3D-mcp.git
   cd Civil3D-mcp
   npm install
   npm run build
   ```

2. Соберите и загрузите плагин Civil 3D:

   ```powershell
   dotnet build .\Civil3D-MCP-Plugin\Civil3DMcpPlugin.csproj -c Release `
     /p:Civil3DReferencesPath="C:\Program Files\Autodesk\AutoCAD 2026\C3D"
   ```

3. Зарегистрируйте Claude Code для этого репозитория:

   ```powershell
   npm run claude:add
   ```

4. Откройте Civil 3D, загрузите плагин и ставьте задачи:
   - «Проверь чертёж перед началом проектирования.»
   - «Начерти фасад по плану в синей рамке: два этажа, кровля как в образце.»
   - «Создай поверхность площадки по этой характерной линии.»
   - «Выпусти листы план/профиль в PDF.»

---

## Возможности

- **Компактная поверхность по умолчанию** — 37 доменных инструментов; все действия доступны через `action`, специализированные имена-алиасы включаются отдельно
- **Черчение и правка** — линии, полилинии, окружности, дуги, текст, размеры, штриховки, блоки (вставка, разбиение, атрибуты), слои, подрезка/удлинение/скругление/фаска/соединение/массив, перемещение, копирование, поворот, масштаб, зеркало, смещение
- **Чтение геометрии** — габариты, вершины, вставки блоков, атрибуты, выделение окном и пересечением
- **3D-тела** — параллелепипед, цилиндр/конус, сфера, тор, клин, пирамида; выдавливание профиля, вращение, сдвиг по траектории, лофт, объединение/вычитание/пересечение, объём и центр тяжести
- **Аудит чертежа** — дубликаты, нулевые линии, незамкнутые контуры, объекты на слое `0`, некорректные штриховки
- **Справка Autodesk в чате** — темы из локальной справки с скриншотами, диаграммами, цитатами и учебными видео Civil 3D
- **Нативные рабочие процессы** — контроль коридора, сравнение поверхностей, старт проекта, преобразование площадок, выпуск листов, общие данные, гидрология
- **Проектирование дорог** — трассы, профили, коридоры, поперечники, вираж
- **Анализ поверхностей** — диапазоны отметок, уклоны, экспозиция, водосборы, объёмы выемки/насыпи
- **Сети** — напорные и самотечные сети, проверка, гидравлический расчёт
- **Выпуск документации** — комплекты листов, план/профиль, экспорт в PDF
- **Контроль качества** — трассы, профили, коридоры, поверхности, сети, стандарты оформления
- **Ведомости объёмов** — земляные работы, материалы коридора, длины труб, площади участков, экспорт в CSV
- **Сметы** — ведомости работ, стоимость материалов
- **Гидрология** — трассировка потока, водосборы, метод рационального стока, время концентрации
- **Площадки** — характерные линии, группы площадок, критерии, построение поверхности
- **COGO/изыскания** — обратная задача, теодолитный ход, решение кривой, фигуры съёмки, импорт LandXML
- **Storm & Sanitary Analysis (SSA)** и подбор прудов-накопителей
- **Перекрёстки** и целевые отображения коридора
- **Видимость** — расчёт и проверка остановочной видимости по AASHTO
- **Конструкции** — создание и правка сборок и подборов

### Защищённые действия

Разрушительные операции, запись файлов, импорт/экспорт и прочие необратимые изменения чертежа проходят трёхшаговую политику:

1. `civil3d_preview_action` с `toolName`, `action` и точными параметрами — проверка, требуется ли подтверждение.
2. Если требуется — `civil3d_request_approval` с теми же значениями: выдаётся короткоживущий одноразовый токен, привязанный к активному чертежу и параметрам.
3. Повторный вызов инструмента с `approvalToken`. Смена чертежа, действия или параметров аннулирует токен.

`CIVIL3D_APPROVAL_MODE=disabled` допустим только в изолированной локальной среде; в рабочей — оставляйте политику по умолчанию.

### Канонические инструменты и алиасы

Алиасы не добавляют возможностей: это узкие удобные имена для действий, уже доступных через доменный инструмент.

| Поверхность | Инструментов | Как вызвать операцию |
|---|---:|---|
| MCP-клиент по умолчанию | 37 доменных | Доменный инструмент + `action` |
| Клиент с включёнными алиасами | полный набор | Доменный инструмент или имя-алиас |
| HTTP `/execute` и оркестрация | полный набор | Все зарегистрированные маршруты |

Примеры эквивалентны:

```json
{ "tool": "civil3d_surface", "parameters": { "action": "volume_calculate", "baseSurface": "Existing Ground", "comparisonSurface": "Finished Grade" } }
```

```json
{ "tool": "civil3d_surface_volume_calculate", "parameters": { "baseSurface": "Existing Ground", "comparisonSurface": "Finished Grade" } }
```

Включить алиасы — задать переменную в окружении, из которого стартует MCP-сервер, и перезапустить подключение:

```powershell
$env:CIVIL3D_ENABLE_TOOL_ALIASES = "true"
npm run start
```

Список операций: ресурс `civil3d://catalog/tools` или [`docs/tools.generated.md`](./docs/tools.generated.md).

---

## Архитектура

```mermaid
flowchart LR
    Client["MCP-клиент\n(Claude / Cline / Cursor)"] <-->|"MCP stdio"| Server["civil3d-mcp\nNode.js"]
    HttpClient["Локальный HTTP-клиент"] -->|"HTTP :3000"| Server
    Server <-->|"JSON-RPC/TCP :8080"| Plugin

    subgraph Civil3D ["Autodesk Civil 3D"]
        Plugin["Civil3DMcpPlugin.dll\nTCP Listener"]
        Queue["Ограниченная очередь"]
        Context["ExecuteInCommandContextAsync"]
        Safety["Блокировка документа + транзакция"]
        API["Civil 3D 2026 .NET API"]

        Plugin --> Queue --> Context --> Safety --> API
    end
```

Операции с базой Civil 3D выполняются в командном контексте Autodesk под ограниченной последовательной очередью. Изменения дополнительно идут в блокировке документа и узкой транзакции; из Node.js чертёж напрямую не правится.

---

## Требования

| Компонент | Версия |
|---|---|
| Node.js | 18+ |
| Civil 3D | 2026 (проверено на живой сборке) |
| .NET SDK | 8.0 |
| Сборки API Civil 3D | Лицензированная локальная установка либо отдельный каталог ссылок |
| Visual Studio | рекомендуется 2022 |

---

## Установка

### 1 — Сборка MCP-сервера (TypeScript)

```bash
git clone https://github.com/Lisson87/Civil3D-mcp.git
cd Civil3D-mcp
npm install
npm run build
```

### 1.5 — Claude Code одной командой

Из корня репозитория на Windows эта команда добавляет сервер в Claude Code и создаёт запись в `.mcp.json`:

```powershell
claude mcp add --scope project --transport stdio civil3d-mcp -- powershell -NoProfile -ExecutionPolicy Bypass -File "$PWD\scripts\claude-bootstrap-and-run.ps1"
```

Зарегистрированный лаунчер сам поставит зависимости и соберёт Node-сервер при первом запуске. Готовые обёртки:

```powershell
npm run claude:add
npm run claude:add:user
npm run claude:print-add
```

### 1.6 — Пакет расширения Claude Desktop

Актуальные Claude Desktop ставят MCP-расширения из `.mcpb`; прежний формат DXT переименован в MCPB, поэтому команда упаковки дополнительно создаёт побайтово совместимый `.dxt`:

```powershell
npm run package:claude
```

Файлы попадают в `dist/claude-desktop/` вместе с контрольными суммами SHA-256. Установка: **Claude Desktop → Settings → Extensions → Advanced settings → Install Extension**. В пакете задаются хост и порт плагина Civil 3D, режим алиасов, уровень логирования и порт локального HTTP-моста (по умолчанию `3000`).

### 2 — Сборка и загрузка плагина C#

**Требуется:** Civil 3D 2026, .NET 8 SDK и лицензированные локальные управляемые сборки API Civil 3D. Двоичные файлы Autodesk в репозитории намеренно не публикуются.

```powershell
$refs = "C:\Program Files\Autodesk\AutoCAD 2026\C3D"
dotnet build .\Civil3D-MCP-Plugin\Civil3DMcpPlugin.csproj -c Release `
  /p:Civil3DReferencesPath="$refs"
# Результат: Civil3D-MCP-Plugin\bin\Release\net8.0-windows\Civil3DMcpPlugin.dll
```

Если `Civil3DReferencesPath` не задан, используется локальный каталог `C_References` (не отслеживается git).

Минимальный состав каталога со сборками:

```text
accoremgd.dll
AcDbMgd.dll
acmgd.dll
AecBaseMgd.dll
AeccDbMgd.dll
AeccPressurePipesMgd.dll
```

**Загрузка в Civil 3D:**

| Способ | Действия |
|---|---|
| **Вручную (NETLOAD)** | Открыть Civil 3D → `NETLOAD` → указать `Civil3DMcpPlugin.dll` |
| **Автозагрузка (рекомендуется)** | Добавить ключ реестра — см. [DEPLOYMENT.md](./docs/DEPLOYMENT.md) |

После загрузки доступны три команды:

| Команда | Назначение |
|---|---|
| `C3DMCPSTART` | Запуск JSON-RPC сервера (стартует и при загрузке плагина) |
| `C3DMCPSTOP` | Остановка сервера |
| `C3DMCPSTATUS` | Состояние сервера, порт, глубина очереди |

### 3 — Настройка ИИ-клиента

**Claude Code:**

```powershell
npm run claude:add
```

**Claude Desktop** — установите собранный `.mcpb`. Для разработки из исходников поддерживается `claude_desktop_config.json`:

```json
{
  "mcpServers": {
    "civil3d-mcp": {
      "command": "node",
      "args": ["C:/path/to/Civil3D-mcp/build/index.js"]
    }
  }
}
```

Перезапустите клиент: появление **иконки молотка** означает, что подключение установлено.

> Docker, публикация в npm, переменные окружения и альтернативные схемы развёртывания — в [docs/DEPLOYMENT.md](./docs/DEPLOYMENT.md).

---

## Примеры запросов

> *«Какие трассы есть в чертеже и какова длина каждой?»*
> → `civil3d_alignment` → имена, диапазоны пикетов, длины

> *«Начерти фасад по плану в синей рамке: два этажа по 3,3 м, кровля как в образце, входов три.»*
> → `civil3d_drawing begin_batch` → `civil3d_layer create` → `civil3d_block insert` → `civil3d_geometry create_dimension` → `commit_batch`

> *«Убери всё, что я нарисовал в этой области, кроме размеров.»*
> → `civil3d_entity erase` с окном `windowX1…windowY2` и `filterType`

> *«Проверь коридор и дай отчёт.»*
> → `civil3d_workflow` с `action: "corridor_qc_report"`

> *«Проследи путь стока от точки (5000, 3200) и оцени пиковый расход по методу рационального стока.»*
> → `civil3d_hydrology` с `action: "watershed_runoff_workflow"`

> *«Выпусти существующий комплект листов план/профиль в PDF.»*
> → `civil3d_workflow` с `action: "plan_production_publish"`

> *«Подбери диаметры водосточной сети под 10-летний ливень и проверь скорости.»*
> → `civil3d_pipe` с `action: "size_network"`, затем `action: "hydraulic_analysis"`

> *«Посчитай объёмы выемки и насыпи между существующей и проектной поверхностями.»*
> → `civil3d_surface` с `action: "volume_calculate"`, затем `action: "volume_report"`

---

## Справочник инструментов

Полный перечень генерируется из манифеста рантайма: [`docs/tools.generated.md`](./docs/tools.generated.md). Английское описание каждого инструмента и примеры — в [README.en.md](./README.en.md).

---

## Совместимость версий Civil 3D

| Версия Civil 3D | Статус | Примечания |
|---|---|---|
| 2023 | Не проверялась | Нужна отдельная проверка совместимости и сборка под соответствующие лицензированные сборки. |
| 2024 | Не проверялась | Нужна отдельная проверка совместимости и сборка под соответствующие лицензированные сборки. |
| 2025 | Не проверялась | Нужна отдельная проверка совместимости и сборка под соответствующие лицензированные сборки. |
| 2026 | Поддерживается, проверена | Укажите `Civil3DReferencesPath` на управляемые сборки 2026. |

Автозагрузка и Startup Suite описаны в [docs/DEPLOYMENT.md](./docs/DEPLOYMENT.md).

---

## Переменные окружения

Все переменные необязательны; значения по умолчанию подходят для локальной связки Civil 3D + Copilot.

### Подключение к плагину (Node → Civil 3D)

| Переменная | По умолчанию | Назначение |
|---|---|---|
| `CIVIL3D_HOST` | `localhost` | Хост, на котором слушает TCP-сервер плагина. |
| `CIVIL3D_PORT` | `8080` | TCP-порт плагина. |
| `CIVIL3D_CONNECT_TIMEOUT` | `5000` | Ожидание подключения к плагину, мс. |
| `CIVIL3D_COMMAND_TIMEOUT` | `120000` | Предел выполнения одной команды, мс. Увеличивайте для тяжёлых перестроек коридора. |
| `CIVIL3D_MAX_RESPONSE_BYTES` | `8388608` | Максимальный размер буферизуемого ответа плагина. |
| `CIVIL3D_LOG_LEVEL` | `info` | `debug`, `info`, `warn`, `error`. Логи пишутся в stderr. |

### Поверхность инструментов и политика

| Переменная | По умолчанию | Назначение |
|---|---|---|
| `CIVIL3D_ENABLE_TOOL_ALIASES` | `false` | `true` — включить все специализированные алиасы вместо компактного набора. |
| `CIVIL3D_APPROVAL_MODE` | `enforced` | `disabled` — только для изолированной одноразовой среды. |

### Границы файловой системы плагина

Задаются в окружении, из которого запускается Civil 3D. Корни разделяются точкой с запятой; любой путь канонизируется и должен оставаться внутри разрешённого корня. Если корни не заданы, используется папка «Документы» текущего пользователя.

| Переменная | По умолчанию | Назначение |
|---|---|---|
| `CIVIL3D_FILE_ROOTS` | Документы пользователя | Общие корни для импорта и экспорта. |
| `CIVIL3D_IMPORT_ROOTS` | `CIVIL3D_FILE_ROOTS` | Корни только для импорта: шаблоны, DEM, LandXML, STM. |
| `CIVIL3D_EXPORT_ROOTS` | `CIVIL3D_FILE_ROOTS` | Корни только для экспорта чертежей и отчётов. |

Существующие файлы не перезаписываются без `overwrite: true`; генерация идёт через временный файл с атомарным перемещением.

### Логирование плагина

Плагин пишет ротационный лог в `%LOCALAPPDATA%\Civil3DMcpPlugin\plugin.log` (5 МиБ на файл, три резервные копии). Переопределяют каталог и уровень переменные `CIVIL3D_MCP_LOG_DIR` и `CIVIL3D_MCP_LOG_LEVEL`, задаваемые до запуска Civil 3D. Состояние лога видно в `civil3d_health`: `logFilePath`, `fileLoggingHealthy`, `fileLoggingError`.

### Справка Autodesk и HTTP-мост

Переменные `CIVIL3D_HELP_*`, `CIVIL3D_VIDEO_CATALOG` и `MCP_HTTP_*` (хост, порт, токен, разрешённые origin и размер тела запроса) с примерами описаны в [README.en.md](./README.en.md#environment-variables).

---

## Диагностика

- **«Плагин не отвечает»** — проверьте, что Civil 3D запущен, плагин загружен, а в `C3DMCPSTATUS` виден порт `8080`. Затем `civil3d_health`.
- **`CIVIL3D.HOST_BUSY`** — предыдущая операция не завершилась за 120 секунд. Проверьте `operationStuck` и лог плагина; при необходимости остановите и запустите сервер командами `C3DMCPSTOP` / `C3DMCPSTART`.
- **Объекты попали не на тот слой** — некоторые команды игнорируют параметр `layer`; проверьте `civil3d_entity get` и при необходимости перенесите `civil3d_layer move_entities`.
- **Размер показывает 0** — для вертикальных размеров используйте `aligned`; у `rotated` с точками на одной вертикали измерение вырождается.
- **Изменения не откатываются `undo`** — команда `undo` чертежа ставится в очередь AutoCAD и не охватывает транзакции плагина; для откатов используйте `begin_batch` / `rollback_batch`.

---

## Документация

- [docs/DEPLOYMENT.md](./docs/DEPLOYMENT.md) — развёртывание, Docker, автозагрузка
- [docs/tools.generated.md](./docs/tools.generated.md) — сгенерированный справочник инструментов
- [README.en.md](./README.en.md) — полная английская документация (оригинал)

## Участие

Issues и pull requests — в [репозитории форка](https://github.com/Lisson87/Civil3D-mcp/issues). Изменения, затрагивающие контракты инструментов, должны сопровождаться обновлением манифеста и прохождением `npm run build` и `npm test`.

## Лицензия

MIT — см. [LICENSE](./LICENSE). Оригинальный проект: [Sacred-G/Civil3D-mcp](https://github.com/Sacred-G/Civil3D-mcp).
