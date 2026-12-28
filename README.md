# 酒鬼女神的酒诡修改器

适用于《酒鬼女神的酒诡》（Drunken Goddess Reflux）的非官方存档修改器，支持简体中文和英文。

通过修改本地存档实现游戏数据调整，无需安装模组，无需修改游戏本体。

## 下载

前往本仓库右侧的 Releases 页面，下载最新版本的 ZIP 压缩包，解压后运行 BacchusEditor.exe 即可。

## 功能介绍

### 角色属性
- 修改角色等级及总经验，支持自动联动
- 修改血量加成，显示预计总酒量
- 修改初始手牌数量
- 修改金币数量

### 游戏进度
- 修改游戏等级
- 修改预计轮次

### 卡牌管理
- 修改卡牌等级
- 解锁或重新锁定特殊卡牌
- 一键全部解锁
- 一键全部满级

### 存档管理
- 自动寻找游戏存档
- 支持手动选择存档路径
- 支持自定义存档名称
- 支持存档、读档及删除存档
- 修改前自动备份原始存档

## 使用方法

1. 正常退出游戏。
2. 打开 BacchusEditor.exe。
3. 确认修改器读取的存档及游戏进度正确。
4. 建议先点击「存档」，备份当前游戏进度。
5. 修改需要调整的数值。
6. 点击「保存修改」。
7. 重新启动游戏，选择继续游戏。

如需恢复存档，点击「读档」，选择对应存档并载入预览，然后点击「保存修改」即可。

## 存档位置

修改器会自动寻找游戏存档。如果无法找到，可以手动选择 GameData.sav。

常见存档路径：

%LOCALAPPDATA%\Bacchus\Saved\SaveGames

手动创建的存档保存在修改器所在目录的「存档」文件夹中。

## 注意事项

- 本修改器仅支持离线存档修改，不支持实时修改。
- 修改前请确保游戏已经完全退出。
- 初始手牌数量请勿超过游戏内实际手牌上限。
- 游戏轮次为推算值，跨等级修改可能导致剧情异常或进度卡死。
- 部分数值可能会被游戏重新计算。
- 游戏更新后，修改器可能需要适配新版本。
- 请妥善保管原始存档。

## 免责声明

本工具仅供个人学习、研究及游戏体验使用，与游戏开发商及发行商无关。

使用本工具可能导致存档异常、游戏进度丢失等问题，请在使用前自行备份存档，并自行承担使用风险。

---

# Drunken Goddess Reflux Save Editor

An unofficial save editor for Drunken Goddess Reflux, supporting Simplified Chinese and English.

This tool edits local save files without requiring mods or modifications to the original game files.

## Download

Go to the Releases section of this repository, download the latest ZIP file, extract it and run BacchusEditor.exe.

## Features

### Character Stats
- Edit player level and total XP with automatic synchronization
- Edit capacity bonuses and view estimated total capacity
- Edit initial hand size
- Edit coins

### Game Progress
- Edit game stage
- Edit estimated round number

### Card Management
- Edit card levels
- Unlock or lock special cards
- Unlock all cards
- Maximize all card levels

### Save Management
- Automatic save file detection
- Manual save file selection
- Custom save slot names
- Save, load and delete manual save slots
- Automatic backups before applying changes

## How to Use

1. Completely exit the game.
2. Launch BacchusEditor.exe.
3. Verify that the correct save file has been loaded.
4. Create a backup using Save slot.
5. Edit the desired values.
6. Click Apply.
7. Restart the game and select Continue.

To restore a save, click Load, select a save slot, preview it and click Apply.

## Notes

- This tool supports offline save editing only.
- Do not exceed the actual in-game hand limit.
- Round numbers are estimated. Skipping stages may cause progression issues.
- Some values may be recalculated by the game.
- Future game updates may affect compatibility.
- Always keep a backup of your original save file.

## Disclaimer

This is an unofficial tool intended for personal use, learning and research.

It is not affiliated with the game's developers or publishers.

Use this tool at your own risk. Always back up your save files before making any changes.
