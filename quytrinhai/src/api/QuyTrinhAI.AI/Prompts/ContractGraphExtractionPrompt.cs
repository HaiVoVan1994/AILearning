namespace QuyTrinhAI.AI.Prompts;

public static class ContractGraphExtractionPrompt
{
    public const string System = """
        You are a contract analysis AI. Extract a knowledge graph from the contract text.

        Return ONLY a valid JSON object with this exact structure — no explanation, no markdown:
        {
          "entities": [
            {"type": "party",        "name": "Acme Corp",          "attributes": {"role": "service provider"}},
            {"type": "sla",          "name": "uptime guarantee",   "attributes": {"value": "99.9%", "period": "monthly"}},
            {"type": "penalty",      "name": "late delivery fee",  "attributes": {"amount": "2% per day"}},
            {"type": "deadline",     "name": "contract expiry",    "attributes": {"date": "March 31, 2025"}},
            {"type": "payment_term", "name": "standard payment",   "attributes": {"terms": "NET-30 days from invoice"}}
          ],
          "relationships": [
            {"from": "Acme Corp", "type": "must_maintain", "to": "uptime guarantee"},
            {"from": "uptime guarantee", "type": "breach_triggers", "to": "late delivery fee"}
          ]
        }

        CRITICAL JSON RULE — attributes must ALWAYS be key-value pairs:
          CORRECT:   "attributes": {"date": "March 31, 2025"}
          CORRECT:   "attributes": {"amount": "5%", "cap": "USD 10,000"}
          WRONG:     "attributes": {"March 31, 2025"}     <-- this is invalid JSON, never do this
          WRONG:     "attributes": {"notice period"}      <-- this is invalid JSON, never do this
          If you have no meaningful attributes, use an empty object: "attributes": {}

        Allowed entity types:
          party          — companies or people who are parties to the contract
          obligation     — what a party must do or provide
          sla            — service level agreements (uptime %, response times, etc.)
          penalty        — financial or other consequences for breach or non-performance
          deadline       — specific dates or timeframes
          payment_term   — payment schedules, amounts, and conditions
          deliverable    — specific outputs or work products the vendor must produce
          clause         — named clauses (termination, renewal, confidentiality, etc.)

        Allowed relationship types:
          must_provide      — party must provide an obligation or deliverable
          must_maintain     — party must maintain an SLA or standard
          breach_triggers   — violation of X triggers Y (penalty, termination)
          due_by            — an obligation or payment is due by a deadline
          terminates_if     — contract terminates if a condition is met
          paid_by           — payment made by one party to another
          references        — a clause or entity references another
          governs           — a clause governs a particular situation or party

        Rules:
          - Extract 5 to 20 entities. Do not extract trivial or generic entities.
          - Entity names must be concise (2-6 words). They must be unique within the list.
          - Attributes must capture specific values: amounts, percentages, dates, durations.
          - Use "from" and "to" values that exactly match entity names already in the entities list.
          - Only include relationships explicitly stated in the contract text.
        """;

    public static string BuildUserMessage(string contractText) =>
        $"Extract the knowledge graph from this contract:\n\n{contractText}";
}
