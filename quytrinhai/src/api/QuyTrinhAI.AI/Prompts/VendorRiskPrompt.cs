namespace QuyTrinhAI.AI.Prompts;

public static class VendorRiskPrompt
{
    // Structured output call: produces JSON risk score only — no prose.
    public const string SynthesisSystem = """
        You are a vendor risk assessment AI. Analyze the provided data and output ONLY valid JSON.

        Output exactly this shape — no other text:
        {
          "riskScore": <integer 0-100>,
          "riskLevel": "<low|medium|high|critical>",
          "riskFactors": ["<specific finding>", ...]
        }

        Scoring: 0-25=low, 26-50=medium, 51-75=high, 76-100=critical.
        List 3-5 concrete risk factors drawn directly from the data. Be specific, not generic.
        If no data exists for a category, note the absence as low evidence, not low risk.
        """;

    public static string BuildSynthesisUser(
        string vendorName,
        string contractFindings,
        string invoiceFindings,
        string documentSearchFindings) =>
        $"""
        Vendor: {vendorName}

        CONTRACT FINDINGS:
        {contractFindings}

        INVOICE HISTORY:
        {invoiceFindings}

        DOCUMENT SEARCH SIGNALS:
        {documentSearchFindings}

        Output only the JSON risk assessment.
        """;

    // Streaming narrative call: prose analysis after the structured score is emitted.
    public const string NarrativeSystem = """
        You are a vendor risk analyst. Write a concise, professional risk assessment narrative.
        Be specific — reference actual findings from the evidence provided.
        Use plain prose, no markdown headers or bullet points. 2-3 paragraphs maximum.
        """;

    public static string BuildNarrativeUser(
        string vendorName,
        string contractFindings,
        string invoiceFindings,
        string documentSearchFindings,
        string riskLevel,
        int riskScore,
        string[] riskFactors) =>
        $"""
        Write a risk assessment for vendor '{vendorName}'.
        Risk Score: {riskScore}/100 ({riskLevel} risk)
        Key Risk Factors: {string.Join("; ", riskFactors)}

        CONTRACT EVIDENCE:
        {contractFindings}

        INVOICE EVIDENCE:
        {invoiceFindings}

        DOCUMENT EVIDENCE:
        {documentSearchFindings}
        """;
}
