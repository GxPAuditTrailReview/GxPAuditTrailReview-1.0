# Choosing the AI model that analyses your audit trails: OpenAI or Azure / Microsoft Foundry, and why your data does not train it

GxPAuditTrailReview checks every audit trail record with 19 rules. Rules are precise but literal: they find what someone thought to write a rule for. After the rules have run and the scan is saved, the application can also hand the scan to a **large language model (LLM)** and ask it to read the data the way an experienced GxP reviewer would: spotting an unusual pattern, a user behaving oddly, a sequence of changes that makes no sense, and suggesting what to look at. The result appears in the scan's *AI Analysis* tab, next to the rule findings.

This article explains who can run that analysis (OpenAI directly, or your own **Azure OpenAI / Microsoft Foundry** resource), what an administrator can choose and tune, and the question every QA and IT department asks first: *is it safe to send audit trail data to an AI?*

## What the AI step does, and what it does not

- **It is an addition to the rules, never a replacement.** The rule-based findings are computed and stored first. The AI step runs afterwards in the background, and if it is slow, switched off, misconfigured or down, the scan is unaffected. The AI Analysis tab simply stays empty.
- **It produces observations and recommendations, not decisions.** The reviewer reads them, decides what is relevant, and records the conclusion. The model has no access to change a finding, a review status or any other data.
- **It runs for every scan, whichever way the file arrived**: manual upload, FTP drop folder or the Integration Hub API. The tab behaves the same everywhere.
- **It can be switched off completely**, with one toggle, by an administrator. When it is off, nothing is sent anywhere, and the tab says so instead of looking merely empty.

## Where the model runs: two options

An administrator picks the **provider** on the *AI Analysis* tab of the Admin Panel settings.

| | **OpenAI** | **Azure OpenAI / Microsoft Foundry** |
|---|---|---|
| What it is | OpenAI's own API service | Models hosted in **your own** Azure resource (the Azure OpenAI service, now delivered through Microsoft Foundry) |
| Endpoint | OpenAI's public API by default; can be pointed at an OpenAI-compatible gateway or proxy | The base address of your resource, which you enter |
| Authentication | An API key | An API key for your resource |
| Contract and data terms with | OpenAI | Microsoft, under your existing Azure agreement |
| Where the data is processed | Per OpenAI's service and your account settings | In the Azure region you chose for the resource, per your Azure agreement |

In practice:

- **Choose Azure OpenAI / Microsoft Foundry** if your organisation already has an Azure tenant and contract, wants the AI processing under the same agreement, the same compliance scope and the same data-residency choices as the rest of its Azure services (for example a resource in an EU region), or has a policy that data may only go to approved, contracted cloud platforms. For most regulated companies this is the easier conversation with IT security and procurement.
- **Choose OpenAI** if you have no Azure footprint and want the simplest start, with an account you already hold.
- **Use a gateway** if your organisation routes all AI traffic through a central proxy that logs, filters or controls it. The endpoint can be set to an OpenAI-compatible address for exactly that.

Both options are driven by the same application code and the same request, so the analysis you get does not depend on the route. Only the address and the key differ. Azure OpenAI and Microsoft Foundry are one choice in the list, because for the application they are the same thing: an OpenAI-compatible endpoint in your resource.

## What an administrator can choose and tune

Everything below is on one page (*Admin Panel, Settings, AI Analysis*) and takes effect on the next analysis, with no restart.

| Setting | What it does |
|---|---|
| **AI analysis on/off** | Switches the whole feature. Off means no data leaves the system for analysis. |
| **Provider** | OpenAI, or Azure OpenAI / Microsoft Foundry. |
| **Endpoint** | The service address. Optional for OpenAI (defaults to the public API), required for Azure / Foundry. |
| **API key** | Stored encrypted; never shown again after saving. Rotating it is a matter of entering a new one. |
| **Model** | Chosen from a short list: currently `gpt-4o-mini` (the default, an economical model) and `gpt-5-mini` (a newer one). For Azure / Foundry, use the name of the model deployment in your resource. |
| **Temperature** | How adventurous the model's wording is, from 0 to 2. Lower values give more repeatable, conservative output, which suits a compliance review. |
| **Max output tokens** | An optional ceiling on the length of the answer. Blank means the model's own maximum. |
| **Request timeout** | How long a single analysis may take, from 5 to 300 seconds, before it is abandoned. |
| **Full-scan row threshold** | Scans up to this size (default 300 rows) are sent to the model in full, so it can notice a pattern the rules did not flag. |
| **Max findings per analysis** | For larger scans, how many rule findings (default 200) are sent, sampled evenly across the scan, together with a whole-scan statistical summary. |
| **System role message** | The standing instruction that sets the model's role, by default a senior GxP QA expert specialised in 21 CFR Part 11 and audit trail review. |
| **Test connection** | Sends a minimal request using the values currently on screen, even unsaved ones, and shows whether it worked. Nothing is saved or logged by the test. |

A few notes on using these sensibly:

- **The model list is deliberately short.** The application expects the model's answer in a particular structure, and a different model can change or break that. So a model joins the list only after it has been tested with the application, not by typing any name. This is a feature in a validated environment: the models you can select are the models that were checked.
- **Change one thing at a time, and test.** After changing the model or temperature, use *Test connection*, then run a known file and look at the result before relying on it. Newer models do not always accept every setting (some, for example, restrict temperature to their default), and the test will tell you.
- **Mind the size settings.** The two row settings are the main control over *how much* data is sent and how much each analysis costs. Smaller values send less data; larger values give the model more to work with.
- **Changes are recorded.** Saving AI settings is written to the application's own audit trail, with the API key deliberately left out of the record. Treat a change of provider, endpoint or model as a configuration change under your normal change control.

## Is it safe? The question of "the model learns from my data"

The concern is reasonable: if audit trail data went into a public AI and became part of what it knows, regulated data could surface in someone else's answer. Here is how that works, and how it does not.

**A model does not learn while it is being used.** The models used here are fixed, already-trained files. Sending a request to one is like asking a question of a finished book: the request is processed, the answer is returned, and the model itself is not changed by it. There is no mechanism by which your audit trail is absorbed into the model during analysis.

**The remaining question is the provider's policy.** The only way data could shape a model is if the provider deliberately collected it and used it in a later round of training. That is a matter of contract and policy, and for the two options here the stated position is the one a regulated customer needs:

- **Azure OpenAI / Microsoft Foundry:** Microsoft states that the prompts and completions sent to the service are not used to train the underlying models, are not shared with OpenAI or other customers, and are processed within the region and terms of your Azure agreement.
- **OpenAI API:** OpenAI states that data sent through its business API is not used to train its models unless the customer explicitly opts in.

Two honest qualifications:

1. **These are the providers' commitments, not something GxPAuditTrailReview can enforce.** The application cannot see inside the provider. Read the current terms yourself, and have your legal and QA functions accept them, as you would for any supplier of a GxP-relevant service. Terms change; check them at selection and at each supplier review.
2. **"Not used for training" is not the same as "not stored".** Providers may keep requests for a limited time for abuse monitoring, and some offer stricter options (for example zero or reduced retention, or an exemption from abuse-monitoring storage) on request, typically for enterprise customers. If your policy requires it, ask for it and record the answer.

So the accurate statement is: **the data does not train the model, because the model does not learn from requests and the providers commit not to use API data for training, but the data does travel to a third party and must be covered by the same supplier assessment as any other.**

## What exactly is sent

Being clear about this is part of being safe.

- **Content:** the scan's audit trail data. This includes user names, timestamps, objects, and old and new values, because those are what the analysis needs. A small scan is sent whole; a large one is sent as a capped, sampled set of findings plus statistics, not as the entire file.
- **Instructions:** the system role message you configured and a fixed, GxP-focused prompt describing what to look for and how to answer.
- **Not sent:** your database, your other scans, your settings, user accounts or passwords, and the API keys of the application.
- **Pseudonymisation:** the data is sent as it is in the audit trail. There is currently no masking of user names. If user names in your audit trails are personal data under your privacy rules, treat that as part of your assessment, and prefer a provider and region covered by your data protection agreements.

## Controls that make it acceptable in a regulated setting

| Control | How it is provided |
|---|---|
| **Opt-out** | A single toggle turns the whole feature off |
| **Data residency** | Azure OpenAI / Foundry resource in the region you choose; or a gateway under your control |
| **Contractual coverage** | The provider is your existing supplier (Azure) or one you assess like any other |
| **Secret handling** | API key encrypted at rest, never redisplayed, excluded from audit records |
| **Fail-safe** | AI failure never fails or alters a scan; rule results are always complete without it |
| **Human accountability** | Output is advisory; the reviewer decides and signs off |
| **Controlled configuration** | Selectable models are a tested list; every settings change is audit-trailed |
| **Bounded exposure** | Row and finding limits cap how much data is sent per scan |

## Recommended approach

1. **Decide whether to use it at all.** It adds value by catching what rules miss, but it is optional. Make that decision deliberately, document it, and leave it off until your assessment is complete.
2. **Choose the provider that fits your contracts.** For most regulated organisations that is their Azure resource in a suitable region.
3. **Assess the supplier.** Cover training-use, retention, region, sub-processors and incident handling in the terms you accept.
4. **Start with the default model and moderate temperature,** use *Test connection*, and run a known scan.
5. **Document the configuration** (provider, region, model, temperature, row limits, system message) as part of your computerised-system documentation, and keep changes under change control.
6. **Keep the human step explicit.** In your procedure, state that AI observations are leads to investigate, not conclusions, and that the reviewer remains accountable.

## Frequently asked questions

**Which AI providers does GxPAuditTrailReview support?**
OpenAI, and Azure OpenAI / Microsoft Foundry. An OpenAI-compatible gateway can be used by setting the endpoint.

**Does the AI learn from my audit trail data?**
No. The model is a fixed, pre-trained model and is not changed by requests. The providers also state that API data is not used to train their models. Confirm the current terms with your supplier assessment.

**Is my data stored by the provider?**
Possibly for a limited time, for abuse monitoring, depending on the provider and your agreement. Stricter retention options exist; ask for them if your policy needs them.

**Can I choose the model?**
Yes, from a short list of models that have been tested with the application (currently `gpt-4o-mini` and `gpt-5-mini`).

**Can I tune its behaviour?**
Yes: temperature, maximum answer length, timeout, how much data is sent, and the system role message.

**What if I do not want to send data to an AI at all?**
Switch the feature off. Rule-based review is unaffected.

**Does AI analysis slow down uploads or the review?**
No. It runs in the background after the scan is saved.

**Can the AI change findings or review decisions?**
No. It only adds observations to the AI Analysis tab.

## Summary

The AI analysis gives the reviewer a second reader that is good at patterns the rules do not describe. You choose where that reader runs, in your own Azure resource or at OpenAI, which model it is and how it behaves, and you can turn it off. The model does not learn from your audit trails, and the providers commit not to train on API data, but the data does leave your systems, so the decision belongs under the same supplier assessment, data protection review and change control as any other GxP-relevant service. Done that way, it is a useful addition that leaves the review record, the reviewer's decision and the signature exactly where they were.
