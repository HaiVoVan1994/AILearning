# RAG & Vector Search — Buổi học ngày 18/06/2026

## 1. Chunking

Kĩ thuật tách document thành nhiều phần nhỏ trước khi embed.

| Kĩ thuật | Cách hoạt động | Khi nào dùng |
|---|---|---|
| Fixed size | Cắt đúng N chars | Đơn giản, general — QuyTrinhAI đang dùng |
| Paragraph | Cắt theo `\n\n` | Documents có structure rõ |
| Sentence | Cắt theo ranh giới câu (regex/NLP) | Text tự nhiên, cần cẩn thận dấu chấm trong số/tên |
| Recursive | Thử paragraph → sentence → word → char | **Production phổ biến nhất** — LangChain default |
| Semantic | Embed từng câu, cắt khi similarity thấp | Accurate nhất nhưng tốn N embed calls |

**Upgrade tự nhiên cho QuyTrinhAI:** Fixed size → Recursive chunking.

**Hyperparameters (do mình quyết định):**
- Chunk size: 1500 chars (QuyTrinhAI hiện tại) — tiếng Việt nên tăng lên 2000-2500
- Overlap: 150 chars — phần cuối chunk trước lặp lại ở đầu chunk sau, tránh cắt đứt ý

---

## 2. Embedding

Mỗi chunk được đưa qua embedding model → ra vector (dãy N số thực).

```
"Bên vi phạm phải bồi thường 10%..." → [0.23, -0.11, 0.87, ...] (768 số)
```

- Vector là **tọa độ ngữ nghĩa** — câu có nghĩa gần nhau thì vector gần nhau
- QuyTrinhAI dùng `nomic-embed-text` → 768 dimensions
- **1 chunk = 1 vector**

**Ước lượng số vectors:**
```
số vectors = số documents × (document size / chunk size)
Ví dụ: 100 tenants × 500 contracts × 10 chunks = 500,000 vectors
```

---

## 3. Vector Search — C# vs pgvector

**Cách hiện tại (C# — real[]):**
```
Load TẤT CẢ vectors lên RAM → tính cosine similarity từng cái → lấy top 5
```
- Ổn với vài nghìn vectors
- Chậm và tốn RAM khi lên hàng trăm nghìn vectors

**pgvector:**
```sql
SELECT text FROM chunks
ORDER BY embedding <=> query_vector  -- cosine similarity operator
LIMIT 5
```
- Tính toán trong Postgres, không load lên RAM
- Thuật toán cosine similarity **giống hệt nhau** — chỉ khác nơi thực thi
- Có thể đánh **HNSW index** → O(log n) thay vì O(n)

**HNSW index:**
- Tìm kiếm gần đúng 95-99% — đủ tốt cho RAG
- Auto update khi insert (giống SQL index) nhưng chậm hơn B-tree một chút
- Với bulk insert: nên insert hết rồi mới build index

**Rule of thumb khi nào cần vector DB:**
```
< 100 tenants, documents vừa         → pgvector thoải mái
~ 1,000 tenants                      → bắt đầu monitor
> 10,000 tenants hoặc filter phức tạp → cân nhắc Qdrant/Pinecone
```

---

## 4. Filter + Vector Search

Metadata **không embed vào vector** — để ở column riêng, query kết hợp:

```sql
SELECT * FROM chunks
WHERE tenant_id = 'tenant-A'      -- filter bình thường
AND category = 'contract'
ORDER BY embedding <=> query_vector -- vector search
LIMIT 5
```

**pgvector limitation:** WHERE clause phức tạp có thể bypass HNSW index — phải scan nhiều hơn.

**Qdrant** xử lý filter + vector search đồng thời → nhanh hơn khi filter phức tạp.

---

## 5. Các loại Vector Database

| Loại | Ví dụ | Khi nào dùng |
|---|---|---|
| Dedicated | Pinecone, Qdrant, Weaviate | Scale lớn, filter phức tạp |
| Relational + extension | pgvector (Postgres) | Đã dùng Postgres, scale vừa |
| Multi-model | MongoDB Atlas, Redis, Elasticsearch | Đã dùng những DB này rồi |

**Với QuyTrinhAI:** pgvector (qua Supabase) là đủ. Qdrant là bước tiếp theo nếu cần scale.

---

## 6. GraphRAG — Khi vector không đủ

**Vấn đề của pure RAG:**
- Mỗi chunk độc lập — không biết mối quan hệ giữa chunks
- Ví dụ: "ABC vi phạm thì sao?" cần biết ABC = Bên A (chunk 1) VÀ Bên A vi phạm → bồi thường 10% (chunk 3)

**GraphRAG giải quyết:**
```
Upload → LLM extract entities + relationships → lưu graph
Query  → tìm node liên quan → BFS depth 2 → serialize subgraph → nhét vào context
```

**Ai quyết định entity/relationship?** LLM — thông qua prompt.

**Vì prompt = probabilistic nên cần:**
- Schema chặt trong prompt (define rõ types, roles)
- Classify contract theo loại trước → prompt riêng cho từng loại
- Eval framework với golden dataset
- Confidence score + human fallback queue

**Production reality:**
```
1 prompt tốt           → ~70-80% accuracy
+ classify by type     → ~85%
+ eval + iterate       → ~90%
+ human fallback       → effective ~98%
```

QuyTrinhAI đã có đủ infrastructure: GraphRAG + evals + human-in-the-loop.

---

## 7. Full RAG Flow

```
[Upload]
Document
  → Chunking (recursive recommended)
  → Embed mỗi chunk (nomic-embed-text)
  → Lưu vào DB (real[] hoặc pgvector)
  → GraphRAG: extract entities/relationships
  → Long-term memory: extract key facts

[Query]
User question
  → Embed câu hỏi → query_vector
  → Vector search: top 5 chunks gần nhất
  → GraphRAG: BFS từ entities liên quan
  → Memory recall: facts liên quan
  → Nhét tất cả vào context
  → LLM trả lời
```

---

## 8. Để bắt đầu session học sâu tiếp theo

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

**Các chủ đề tiếp theo gợi ý (theo thứ tự ưu tiên):**
1. Recursive chunking — implement vào QuyTrinhAI thay fixed size
2. Supabase setup + migrate từ local Postgres + enable pgvector
3. Langfuse — thêm observability/tracing cho LLM calls
4. Multi-tenancy thật sự — implement tenant_id + RLS
5. Model routing — cheap model trước, escalate khi cần
