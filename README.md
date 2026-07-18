# Starlight Tool 工具类脚本集

作者：aoi-seirei-starlight|蓝灵星光

本仓库收录了工作期间编写并沉淀的 Unity 工具类脚本，可直接使用或根据项目需求改造后复用。

---

## 目录

### 一、基础工具

| 脚本 | 功能 |
|------|------|
| `GameFPSController` | 帧率控制，设置目标帧率并支持运行时动态修改 |
| `StandbyCtl` | 计时等待，到达指定时间后触发事件回调 |
| `DeleteAllChildrenImmediately` | 立即删除目标物体下所有子物体（反向遍历） |

### 二、UI 组件

| 脚本 | 功能 |
|------|------|
| `ImageAnimation` | Image 组件序列帧播放 |
| `KeepImageAspectRatio` | 保持 Image 图片原始宽高比，自适应目标尺寸 |
| `ScrollSnap` | ScrollRect 翻页吸附，支持横向/纵向、自动计算页数 |
| `TimeDisplayToTMP` | 系统时间显示，以 HH:MM 格式输出到 TextMeshProUGUI |
| `TmpSelf_adaption` | TextMeshPro 文本自适应宽高 |
| `LongPressDetector` | 长按/短按检测，支持自定义阈值和事件回调 |

### 三、交互控制

| 脚本 | 功能 |
|------|------|
| `BlockTouchCtl` | 触摸拦截，指定时间内阻止用户操作并显示提示 |
| `BlockTouchOnly` | 触摸拦截提示单体，由 BlockTouchCtl 动态实例化 |
| `PlayCloseAnimatorAndClose` | 播放关闭动画后执行关闭操作 |
| `rotate` | 物体持续旋转，支持指定轴向和旋转速度 |
| `LookAt` | 面向目标，支持轴向锁定和角度限制 |
| `AnimatorSetParameters` | 通过方法名设置 Animator 的 Bool 参数 |

### 四、场景辅助

| 脚本 | 功能 |
|------|------|
| `FenPing` | 多屏幕分屏，自动激活并设置所有可用显示器 |
| `SceneDrawCircle` | Scene 视图圆形辅助线绘制 |
| `VideoPlayerCompleteEvent` | VideoPlayer 播放完成事件监听 |

### 五、资源加载

| 脚本 | 功能 |
|------|------|
| `GetSprite` | 从文件路径读取图片并转换为 Texture2D |
| `SetAudioCilp` | 从 StreamingAssets 异步加载音频文件 |

### 六、错误处理

| 脚本 | 功能 |
|------|------|
| `ErrorDisplayedToScreen` | 错误信息屏幕显示，区分致命/非致命错误 |

### 七、网络通信

| 脚本 | 功能 |
|------|------|
| `NetworkManageCtl` | Mirror 网络库连接管理器，支持服务器/客户端模式和断线重连 |
| `TcpCommunication` | TCP 通信管理器，支持多客户端连接和数据收发 |
| `UdpCommunication` | UDP 通信管理器，支持关键字监听和事件触发 |
| `MySQLLink` | MySQL 数据库连接组件 |
| `DatabaseManager` | 数据库同步管理器，定时查询并同步数据 |

### 八、串口通信

| 脚本 | 功能 |
|------|------|
| `SerialPortManager` | 多串口管理器（全局单例），管理多个串口设备 |
| `SerialPortClient` | 单串口客户端，对应一台串口设备 |
| `MultiDeviceSerialDemo` | 多设备串口通信示例 |
| `UnityMainThreadDispatcher` | 主线程调度器，用于子线程回调分发到主线程 |

---

## 使用方式

各脚本头部注释中标注了挂载方式（Mountpoint）和功能描述（Description），可直接参考。

部分工具类通过静态方法调用（如 `DeleteAllChildrenImmediately.Work()`），部分需要挂载到 GameObject 上并在 Inspector 中配置参数。

---

## 环境

- Unity 2020+
- 部分脚本依赖第三方库：Mirror（网络）、MySql.Data（数据库）
