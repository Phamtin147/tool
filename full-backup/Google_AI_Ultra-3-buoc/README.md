# Plan A：30GB + Gmail Add On → AI Ultra

单一用途的 Google Play Billing 9.1.0 三阶段工具：

1. `initial`：`g1.30gb + g1.workspace_addon`
2. `add-ultra`：保留 30GB，将 Gmail Add On 替换为 `g1.ai.pro`（Item 级 `WITHOUT_PRORATION`）
3. `strip-base`：移除 30GB，仅保留 `g1.ai.pro`

脚本只拉起 Play 收银台，**不会自动点击订阅**。每一步人工核对并购买后输入 `y`，脚本回查到商品完全匹配的新订单才继续。

## 环境

- Python 3.9+
- 已 root 的 Android 手机或 MuMu 模拟器，已开启 ADB 调试
- 设备已登录目标 Google 账号并可打开 Play 商店、Google One
- 账号已绑定付款方式；开始 `initial` 前不应已有 Google One 订阅
- 电脑安装 adb；也可用 `ADB_PATH` 指定 `adb.exe`

安装 Python 依赖：

```bash
python -m pip install -r requirements.txt
```

脚本自动连接设备、检查 root、重启 Google One，再启动与电脑版本一致的 frida-server，并把 `modules/module_910.apk` 推送到设备。退出时会清理 Frida 进程。不要同时运行多个实例或其他 Frida 会话。

订单回查直接读取 Play 的 `library.db`，不依赖容易超时或发生类加载冲突的 Frida Purchase 回调。

## 使用

Windows 双击：

```text
PlanA_30GB_Gmail_to_Ultra.bat
```

或直接使用命令行。

只读查询 Offer 和当前订阅：

```bash
python multiline_ultra.py --stage inspect
```

执行完整三步：

```bash
python multiline_ultra.py --stage auto
```

从某一步恢复：

```bash
python multiline_ultra.py --stage initial
python multiline_ultra.py --stage add-ultra
python multiline_ultra.py --stage strip-base
```

双击 Bat 后会先要求输入**当前账号别名**（字母、数字、下划线或短横线），例如 `account-1`、`account-2`。每个别名自动对应一个独立状态文件，切换 Google 账号后使用不同别名即可；同一账号续跑时继续使用原别名。

命令行默认状态文件为 `multiline-ultra-report/plan-a-state.json`，也可手动指定：

```bash
python multiline_ultra.py --stage auto --state multiline-ultra-report/account-a.json
```

状态不属于目标阶段时会在拉起收银台前停止。不要手工拼接其他账号或其他流程的 token。

## 每步核对

- 第 1 步：30GB、Gmail Add On、今日实际应付、各项优惠和后续总价。
- 第 2 步：保留 30GB、Gmail 被替换、Ultra 生效时间、今日合计、首次合单扣款日期和后续总价。
- 第 3 步：30GB 被移除、最终只保留 Ultra、今日合计、后续价格和生效日期。

第 3 步完成后，Play 订阅页可能仍显示当前周期的组合方案；请确认**下次付款金额只包含 Ultra**，即 30GB 到期后不再续费。

价格和日期以当前账号的 Play 收银台为准，脚本不硬编码任何金额。

## 离线验证

```bash
python -m unittest discover -s tests -v
python -m py_compile multiline_ultra.py plan_a_device.py
python -m zipfile -t modules/module_910.apk
```
