# Google One 多商品订阅链路 · 实测方法（2026-12-04 验证通过）

> 本方法于 2026-12-04 在日区账号上完整跑通，三个验证判据全部通过。
> 平台策略随时可能变化，以下内容仅为当时实测结果。

---

## 一、成果

```
Google One 当前方案：Google AI Ultra
存储额度：30 TB
今天扣款：¥0
首次扣费：2027-01-04  JP¥32,000/月（≈¥1,420 人民币）
```

---

## 二、核心原理

Play 的多商品订阅（`基础项 + 附加项`）有一个特性：

**会员等级由「订阅的第一项（基础项）」决定，不是由最贵的那项决定。**

所以：
- 直接买 Ultra → ¥32,000/月，当场扣款
- **先用低价项做基础项建立订阅，再通过 Item 级替换把 Ultra 换进去，最后移除低价基础项**
  → Ultra 成为基础项，且账单挂到下个周期，当天不扣款

`WITHOUT_PRORATION`（不按比例折算）的作用：

```
新方案立即生效，但不当场结算
账单挂到下一个账期
→ 相当于白用一个周期
```

---

## 三、前置条件

| 项目 | 要求 |
|---|---|
| 设备 | Android 10+，已 ROOT，能装 Google One |
| 网络 | 能正常访问 Google（Play 收银台能加载） |
| 账号 | **无任何活跃 Google One 订阅**（干净号） |
| 账号地区 | 有 `g1.30gb` 这个 SKU（美区/日区都有） |
| 工具 | Billing 9.1.0（旧版没有 Item 级替换 API） |
| 付款方式 | 该国发行的卡（日区用日本卡，美区用美国卡） |

**资格自检**：先查这三个 SKU 能不能查到

```
g1.30gb            → 有价格 = 通过
g1.workspace_addon → 有 eft-1m/2m/3m/6m/12m 免费档 = 通过
g1.ai.pro          → 有价格 = 通过
```

---

## 四、三步法（核心）

### 第 1 步：建立多商品订阅

```json
{
  "items": [
    {"product": "g1.30gb",            "offerToken": "<T1>", "keep": false},
    {"product": "g1.workspace_addon", "offerToken": "<T2>", "keep": false}
  ],
  "expectedProducts": ["g1.30gb", "g1.workspace_addon"],
  "oldToken": ""
}
```

- 收银台显示：`30 GB + Gmail Professional Add On`，JP¥420/月
- **今天会真扣 ¥420**
- 确认后订阅变成 `["g1.30gb", "g1.workspace_addon"]`

---

### 第 2 步：保留基础项，把附加项换成 Ultra

```json
{
  "items": [
    {"product": "g1.30gb", "keep": true},
    {"product": "g1.ai.pro", "offerToken": "<T3>", "keep": false,
     "replaceFrom": "g1.workspace_addon", "replacementMode": 3}
  ],
  "expectedProducts": ["g1.30gb", "g1.ai.pro"],
  "oldToken": "<TOKEN_1>"
}
```

- 收银台显示：`30 GB + Google AI Ultra (30 TB)`
- **关键提示：「您即将从您的订阅中移除"Gmail Professional Add On"」**
- **今天扣 ¥0**（账单挂到 2027-01-04）
- 确认后订阅变成 `["g1.30gb", "g1.ai.pro"]`

---

### 第 3 步：移除 30GB，只保留 Ultra

**⚠️ 这一步最容易踩坑**

```json
{
  "items": [
    {"product": "g1.ai.pro", "offerToken": "<T3>", "keep": true}
  ],
  "expectedProducts": ["g1.ai.pro"],
  "oldToken": "<TOKEN_2>"
}
```

**必须用 `keep: true`，不能写成 `keep: false` + 重新买 Ultra。**

| 写法 | Play 的反应 |
|---|---|
| `keep: false` + offerToken（重新买 Ultra） | ❌ 「您已经拥有此内容」 |
| **`keep: true`（只保留 Ultra）** | ✅ 「您即将从您的订阅中移除"30 GB"」 |

- 收银台显示：`Google AI Ultra (30 TB)`，JP¥32,000/月，2027-01-04 首扣
- **关键提示：「您即将从您的订阅中移除"30 GB"」**
- **今天扣 ¥0**
- 确认后订阅变成 `["g1.ai.pro"]`，Ultra 成为基础项

---

## 五、验证（三个判据，缺一不可）

| # | 位置 | 期望 |
|---|---|---|
| 1 | Google One 首页「当前方案」 | `Google AI Ultra`，按钮是「**管理**」不是「升级」 |
| 2 | Google One 福利页 | `您已获得 30 TB 的存储空间` |
| 3 | Play 订阅页 | 下次付款 = `JP¥32,000`（不是 ¥32,130），套装只剩 1 项 |

**Play 显示有 Ultra ≠ 权益已开通。必须以判据 1 为准。**

---

## 六、踩坑清单

| 现象 | 根因 | 解决 |
|---|---|---|
| 第 3 步「您已经拥有此内容」 | 用了 `keep:false` 重新买 Ultra | 改成 `keep:true` |
| 第 3 步成功但方案还是 Lite | 基础项没移除 | 重跑第 3 步，确认收银台提示「移除 30 GB」 |
| 收银台 `code=0` 但商品没变 | Play 静默丢弃请求 | 看 logcat 的 `responseCode`，别以 `code=0` 判成功 |
| `responseCode 5` | 参数非法（单商品订阅用了 Item 级替换） | 回到多商品订阅形态 |
| `responseCode 6` | 订阅状态拒绝（常见 `autoRenewing=false`） | 先恢复续订，否则只能等到期 |
| 状态与阶段不匹配 | 别名混用 / 上一步没落地 | 用同一别名，或按 `library.db` 实测 token 重建状态 |
| 收银台一闪就关 | 网络断了（`/bulkAcquire` NoConnectionError） | 检查代理，恢复网络后重试 |
| 卡在「正在加载…」 | 同上 | 同上 |
| 「无法加载此页面」 | 同上 | 同上 |

---

## 七、回查订阅状态（唯一真相）

不要用 `queryPurchasesAsync`，直接读 Play 的数据库：

```bash
adb shell "cat /data/data/com.android.vending/databases/library.db > /data/local/tmp/l.db; chmod 644 /data/local/tmp/l.db"
adb pull /data/local/tmp/l.db
sqlite3 l.db "select doc_id, inapp_purchase_data from ownership where doc_id like 'subs:%'"
```

`inapp_purchase_data` 里的 JSON：

```json
{
  "orderId": "SOP.xxxx-xxxx-xxxx-xxxxx",
  "productIds": ["g1.ai.pro", "g1.30gb"],   ← 顺序很重要，第一项是基础项
  "purchaseState": 0,                        ← 0 = 已购买
  "autoRenewing": true,
  "purchaseToken": "..."
}
```

**`productIds` 的第一项就是基础项。** 第 3 步成功后应该只剩 `["g1.ai.pro"]`。

---

## 八、账目与止损

| 项目 | 金额 |
|---|---|
| 第 1 步 | 真扣 ¥420（日区） |
| 第 2 步 | ¥0（挂到下周期） |
| 第 3 步 | ¥0（挂到下周期） |
| **今天合计** | **¥420** |
| 2027-01-04 起 | ¥32,000/月 |

**不想续**：`Play → 付款和订阅 → 订阅 → Google One → 取消订阅`
Ultra 用到 2027-01-04。

---

## 九、注意事项

1. **每一步都要人工点「订阅」**，脚本只能拉起收银台，不能代点
2. **不要反复拉起收银台试探金额** —— 每次拉起都可能消耗 offer 资格
3. **网络必须稳定** —— `/bulkAcquire` 断一次就失败，且可能留下 pending 状态
4. **必须干净号** —— 已有订阅的号会在资格闸门就被拦
5. **别名不能混用** —— 同一个号的三步必须用同一个别名，否则状态对不上
6. **地区要匹配** —— 账号地区、付款卡国家、出口 IP 三者要一致，否则商品目录或收银台会出问题

---

## 十、免责

本方法为技术研究记录，仅适用于**自己的账号**与**合规支付方式**。
高频换购可能触发风控复核，极端情况下权益被撤销并退款。
平台策略随时变化，以上内容可能随时失效。
