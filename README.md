# Shadows of Terminus — Курсовая работа «Методы оптимизации игровых проектов»

Изолированный проект оптимизации 3D-уровня **`Level1_Telegraph.unity` («Комната Телеграфиста»)** на **Unity `6000.0.40f1`** и **URP `17.0.4` (Render Graph)** (Трек А — оптимизация собственного проекта).

## Теги и история оптимизации

- **`v1.0-before`** (`5c0c66b`) — базовый неоптимизированный прототип + замороженный модуль замеров `BenchmarkRunner.cs`.
- **`ae7a939`** — `opt(cpu)`: кэширование ссылок, `Physics.RaycastNonAlloc` + `LayerMask` без LINQ, событийный UI + `DynamicHUDSubCanvas` + отключение 38 `raycastTarget`, `MaterialPropertyBlock`, замена 278 `AmbientDecorProp.Update()` единым `AmbientDecorManager`.
- **`3916780`** — `opt(gpu)`: 6 общих SRP-Batcher материалов `Custom/PS1_Lit`, `BatchingStatic` на 260 объектах, отключение `Cast Shadows` на 254 мелких предметах, сокращение теневых ламп с 8 до 2, настройка теней (`1024/512`, `2` каскада, `16 м`), отключение `SSAO` / `MSAA 4x` / `CopyDepth` / `CopyOpaque`, оптимизация 6 `ParticleSystem`.
- **`112cca3`** — `opt(memory)`: удаление 12 неиспользуемых 2K Normal/Metallic карт, сжатие текстур `CompressedHQ` (`Read/Write = false`), перевод 7 WAV на `Vorbis 70%` (`Streaming` / `CompressedInMemory + Mono`).
- **`f49d4e3`** — `opt(build)`: очистка `Packages/manifest.json` от 11 лишних UPM-пакетов и 14 модулей, удаление 27 дублирующих папок (`HDRP/PBR/UNREAL/Models pack psx`), `Managed Stripping Level = High` + `link.xml`, компрессия `LZ4HC`.
- **`v2.0-after`** (`167518d`) — калибровка визуального паритета (`_VertexJitter = 0.08`, `512` `Bilinear` + `MipMaps`).

> Неизменность модуля замеров подтверждается командой:
> `git diff v1.0-before..v2.0-after -- Assets/Scripts/Benchmark/BenchmarkRunner.cs` (пустой diff).

## Итоговые результаты (`1920×1080`, VSync Off, Intel Core i5-12600 + NVIDIA RTX 5070 Ti)

| Метрика | Источник | `v1.0-before` | `v2.0-after` | Изменение |
|---|---|---:|---:|---:|
| **Mean FPS** | Release (3 прогона) | 49.09 | **1091.75** | **+2124.1% (×22.2)** |
| **Mean Frame Time** | Release (3 прогона) | 20.377 мс | **0.917 мс** | **−95.5%** |
| **P95 Frame Time** | Release (3 прогона) | 22.188 мс | **1.289 мс** | **−94.2%** |
| **Кадров > 16.67 мс (из 600)** | Release (3 прогона) | 600.0 (100%) | **0.0 (0%)** | **−100.0%** |
| **Time to First Frame** | Release (3 прогона) | 918.5 мс | **600.7 мс** | **−34.6%** |
| **GC Gen0 Collections** | Release (3 прогона) | 20.0 | **1.0** | **−95.0%** |
| **Размер Release-билда** | Диск | 474.52 МБ | **78.90 МБ** | **−83.4%** |
| **Размер `ShadowsOfTerminus_Data/`** | Диск | 426.17 МБ | **30.68 МБ** | **−92.8%** |
| **Mean Draw Calls / Batches** | Development (3 прогона) | 2155.9 / 2151.3 | **200.9 / 173.2** | **−90.7% / −91.9%** |
| **Mean GC Alloc / Frame** | Development (3 прогона) | 22 855 Б | **57 Б** | **−99.7%** |
| **Peak Texture Memory** | Development (3 прогона) | 969.62 МБ | **42.61 МБ** | **−95.6%** |
| **Audio Memory** | Unity Profiler | 22.2 МБ | **4.6 МБ** | **−79.3%** |

## Воспроизведение замеров

Обычный запуск `ShadowsOfTerminus.exe` открывает игровой режим. Для детерминированного прогона бенчмарка:

```powershell
.\Builds\After_Release\ShadowsOfTerminus.exe --bench --run=1 --tag=check --width=1920 --height=1080 --warmup=60 --frames=600
```

Агрегация результатов по 3 прогонам:

```powershell
python .\BenchmarkScripts\aggregate_results.py .\BenchResults before_release after_release
```
