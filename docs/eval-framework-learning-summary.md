# Evaluation Framework — Buổi học ngày 19/06/2026

## 1. Eval là gì — và không phải là gì

**Eval ≠ test code thông thường.** Test code check logic deterministic (`if x then y`). Eval check chất lượng output **probabilistic** — AI có thể trả lời đúng 9/10 lần với cùng input, và đó là bình thường, không phải bug.

**Cách nhìn đúng — không phải thứ bậc:**
```
Prompt là giả thuyết.
Eval là cách kiểm chứng giả thuyết đó đúng hay sai.
```
Không có eval → bạn chỉ "cảm thấy" prompt mới tốt hơn, không biết chắc. Đây là lý do Decision #39 (KPI eval) bắt được lỗi mà code review bỏ lỡ.

---

## 2. Golden case — định nghĩa chính xác

**Golden case = Input (dữ liệu thật) + Expected output (đáp án đúng do người tự verify).**

```
Prompt (CỐ ĐỊNH — cái đang test)
        +
Input (ĐỔI theo từng case — đây là "golden case")
        ↓
   Output thật   vs   Expected output
        ↓
     So sánh → pass / fail
```

**Sai lầm thường gặp:** nghĩ golden case là "prompt + expected". Sai — prompt không đổi giữa các case, input mới là phần thay đổi.

**Circular validation — bẫy dễ rơi nhất:** dùng LLM tạo input VÀ dùng LLM tạo expected output → eval không kiểm tra gì cả, vì so sánh model với chính nó. Expected output phải do **con người tự đọc và verify**, độc lập với model.

---

## 3. Golden case liên quan gì đến data thật trong production?

**Câu trả lời: KHÔNG liên quan trực tiếp.** Đây là hai luồng tách biệt:

| | Luồng Production | Luồng Eval |
|---|---|---|
| Data | Contracts thật của khách hàng | 5-10 golden case cố định |
| Mục đích | Xử lý việc thật | Kiểm tra prompt/code có đúng không |
| Có đáp án đúng sẵn? | Không | Có (người tự viết) |
| Khi nào chạy | Liên tục, mọi lúc | Khi sửa prompt/code/model |

**90 contracts mới không tự động cần thêm golden case.** Golden case chỉ thêm khi gặp **failure mode mới** (pattern lỗi chưa từng thấy) — không thêm theo số lượng document.

**Quy trình đúng khi có data mới:**
1. Golden set giữ nguyên, hệ thống cứ chạy bình thường
2. Spot-check một mẫu nhỏ kết quả thật (không đọc hết)
3. Thấy lỗi **mới** → thêm vào golden set
4. Sửa prompt để fix
5. Chạy lại **toàn bộ** golden set (cũ + mới) — đây là **regression check**, đảm bảo fix A không phá case B đã pass trước đó

---

## 4. Vậy làm sao biết prompt có work với data thật (không có đáp án đúng sẵn)?

Đây là giới hạn thật của eval — eval chỉ trả lời "prompt mới có hỏng case cũ không", **không trả lời** "prompt có đang đúng với 90 contracts thật không". Đó là bài toán khác: **production monitoring**.

**3 tín hiệu gián tiếp (không có cách nào biết chắc 100%):**

1. **Confidence score** — flag case có điểm thấp để review riêng (đã có pattern này ở `ApplyConfidenceCap` — Support Triage)
2. **Spot-check sampling** — tự đọc ngẫu nhiên 5-10/90 case mỗi tuần, so với output AI
3. **User feedback loop** — nút "Sai rồi" trong UI, để người dùng thật tự lọc case sai

**Vòng khép kín quan trọng nhất:** khi 1 trong 3 tín hiệu trên phát hiện lỗi thật → quay lại thêm golden case mới → sửa prompt → chạy lại eval để confirm không phá case cũ. Eval (trước deploy) và monitoring (sau deploy) nối thành một vòng tròn liên tục, không tách biệt.

---

## 5. Bốn dạng eval — theo cách check đúng/sai

| Dạng | Cách hoạt động | Dùng cho | QuyTrinhAI đã có? |
|---|---|---|---|
| **Deterministic check** | So sánh giá trị chính xác (`==`) | Số liệu, enum, field JSON | ✅ KPI (`achievementPercent`) |
| **Similarity check** | Cosine similarity giữa embeddings | Câu trả lời tự nhiên, RAG Q&A | ❌ Chưa làm |
| **LLM-as-judge** | Model khác chấm điểm 0-100 + lý do | Văn xuôi, giải thích, tư vấn | ✅ KPI (prose quality) |
| **Structural check** | Kiểm tra hình dạng output (entity count, relationship hợp lệ) | Graph, list, JSON array | ❌ Chưa làm |

**GraphRAG cần dạng 2 + 4** (similarity + structural) — vì output là một graph, không thể so khớp từng chữ như KPI (deterministic). Ví dụ: entity "ABC Corp" model extract ra có thể viết khác chữ nhưng đúng nghĩa → so bằng embedding; relationship trỏ tới entity không tồn tại → structural check bắt lỗi này.

---

## 6. Ba vấn đề sâu — eval có thể tạo cảm giác an toàn giả

### 6.1 Circular validation
Dùng AI tạo cả input và đáp án đúng → eval pass 100% nhưng không kiểm tra gì thật. **Fix:** người tự đọc hợp đồng, tự viết expected output.

### 6.2 Domain drift
Golden set viết tháng 1, nhưng khách hàng/loại hợp đồng giờ đã khác → eval vẫn pass nhưng không còn đại diện cho thực tế. **Fix:** review lại golden set định kỳ (mỗi quý), không chỉ thêm case khi có lỗi.

### 6.3 Overfitting vào golden set
Sửa prompt bằng cách thêm exception riêng cho từng case fail ("nếu thấy X thì làm Y") → prompt học vẹt 5 case, không học pattern thật, fail ngay ở case thứ 6. **Fix:** giữ một **holdout set** — case không bao giờ dùng để sửa prompt, chỉ dùng kiểm tra cuối cùng.

---

## 7. Câu hỏi cốt lõi nhất — vượt qua "đúng bao nhiêu %"

> **Eval đo chất lượng của *output*, hay độ tin cậy của *quyết định* dựa trên output đó?**

90% đúng nghĩa là vẫn còn 10% sai. Câu hỏi kiến trúc thật sự: **khi rơi vào 10% đó, hệ thống có biết nó đang sai, hay tự tin sai một cách im lặng?**

Liên hệ trực tiếp: Decision #47 — *"8B models return confidence=100 for legal threats (plausible reply = confident)"*. Đây chính là **calibration failure**: model tự tin nhưng không đúng.

**Hai khái niệm cần để hỏi đúng câu này:**
- **Calibration** — khi model nói "chắc 90%", nó có thật sự đúng 90% trường hợp không, hay luôn nói 90% bất kể đúng sai?
- **Asymmetric cost** — không phải lỗi nào cũng giá trị bằng nhau. Sai tên `party` ít nguy hiểm hơn bỏ sót `penalty` clause (có thể gây thiệt hại tiền thật).

---

## 8. Giải pháp 3 bước cho Decision Reliability (áp dụng GraphRAG)

### Bước 1 — Phân tier theo mức nguy hiểm khi sai *(làm tay, domain knowledge)*
| Tier | Loại entity/relationship | Hậu quả nếu sai |
|---|---|---|
| Cao | penalty, breach, liability clause | Mất tiền thật |
| Trung | SLA, deadline, obligation | Review chậm |
| Thấp | party name, date format | Ít hại |

**Việc làm tay đầu tiên, trước khi viết code:** tự đọc 10 contracts gốc, tự liệt kê entity/relationship nào thuộc tier nào — đây là domain knowledge, AI không tự làm được.

### Bước 2 — Đo calibration trên golden set *(kỹ thuật, không phải đo accuracy thường)*
- Chạy 20-30 case, nhóm theo confidence model báo (90-100%, 70-90%, <70%)
- Trong mỗi nhóm, tính % entity **đúng thật** so với expected
- Nếu nhóm "90-100% confidence" mà chỉ đúng thật 60% → confidence score bị miscalibrated, không dùng để lọc được

### Bước 3 — Route theo 2 trục (tier × calibration thật)
- Tier cao + bất kỳ confidence → **luôn** human review (giá sai quá đắt)
- Tier trung + confidence thấp (theo calibration đã verify) → review queue
- Tier trung/thấp + confidence cao (đã verify calibrated) → auto-accept

Đây là mở rộng 2 chiều của `ApplyConfidenceCap` hiện tại (chỉ có 1 chiều — confidence).

---

## 9. Để bắt đầu session học sâu tiếp theo

Paste đoạn này vào Claude khi bắt đầu chat mới:

```
Tôi đang là Tech Lead (Azure, C#, SQL Server, multi-tenant)
học để trở thành AI Solution Architect.

Tôi đang build QuyTrinhAI — SaaS platform cho SME Vietnam.
Stack: .NET 10, React 19, PostgreSQL, Ollama (llama3.1, nomic-embed-text, qwen2.5vl).
AI patterns đã master: RAG, structured output, tool use, vision, ReAct,
multi-agent, GraphRAG, human-in-the-loop, evals.

Tôi muốn học theo kiểu đào sâu — hỏi "tại sao" và "trade-off là gì"
chứ không chỉ "cách dùng". Giải thích bằng ví dụ cụ thể từ project của tôi.

Buổi trước tôi đã học: [paste tên file summary hoặc tóm tắt ngắn]
Hôm nay tôi muốn tìm hiểu: [chủ đề muốn học]
```

**Việc cần làm trước buổi sau (không cần code):**
1. Tự đọc 10 contracts gốc, liệt kê tier (cao/trung/thấp) cho entity/relationship GraphRAG
2. Viết tay 5 golden case đầu tiên (input + expected output tự verify, không dùng LLM tạo expected)

**Các chủ đề tiếp theo gợi ý (theo thứ tự ưu tiên):**
1. Implement `CalibrationChecker` trong C# cho GraphRAG — đo calibration thật trên golden set
2. Supabase migration + pgvector — unblock Phase 5 (Decision #14, #65)
3. Multi-tenancy thật sự — tenant_id isolation + RLS (Decision #71)
4. `ILlmService` abstraction — chuẩn bị swap Ollama → Claude API (Decision #67)
5. Mở rộng eval framework ra ngoài KPI — Contract Review, GraphRAG, ResearchAgent, VendorRisk hiện chưa có golden dataset
