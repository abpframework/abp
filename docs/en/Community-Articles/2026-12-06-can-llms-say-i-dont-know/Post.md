Ask a chatbot for a niche fact, like the exact title of someone’s PhD dissertation, and it will often answer immediately. Ask again and you may get a different answer. Ask a third time and you may get yet another one, all delivered in the same calm, confident tone.

That is the core problem: large language models often sound more certain than they are.

This is not just a funny failure mode. If you are building search assistants, internal copilots, customer support bots, or AI features in a business app, the inability to reliably say “I don’t know” becomes a product risk. Users naturally read fluency as confidence. But model fluency is cheap; trustworthy abstention is not.

Research from OpenAI, Anthropic, and recent abstention-focused evaluation work points to a surprisingly practical conclusion: this is not only a model problem. It is also an incentives problem, an evaluation problem, and a product design problem.

## Why LLMs guess instead of abstaining

At a high level, pretraining teaches a model to predict the next token from patterns in massive text corpora. That works very well for:

- common syntax
- frequently repeated facts
- standard code patterns
- broadly shared world knowledge

It works much less well for arbitrary, low-frequency facts such as:

- an obscure dissertation title
- a person’s exact birthday
- a one-off internal policy detail
- a rare product configuration edge case

These facts do not compress into a robust pattern. If a detail appeared rarely, ambiguously, or inconsistently in training data, the model may not have a stable representation for it.

But the decoding process still requires the model to continue producing tokens. So instead of stopping and saying “I don’t know,” it often generates the most plausible-looking completion.

OpenAI’s own hallucination research used exactly this kind of example: asking for Adam Tauman Kalai’s PhD dissertation title produced multiple different answers, all wrong, all confident. The tone did not signal uncertainty.

### The hidden incentive problem

The behavior gets worse because of how models are commonly evaluated.

In many benchmarks, the scoring rule is basically:

- correct answer = 1
- wrong answer = 0
- “I don’t know” = 0

That means abstaining is punished just as hard as being wrong.

From the model’s perspective, guessing is often rational. On average, a plausible guess can occasionally score a hit. A guaranteed abstention never does. This is very close to the multiple-choice exam effect: when there is no penalty for guessing, guessing wins.

A recent Nature paper formalized this point directly: standard accuracy-only evaluation can incentivize hallucinations because it makes abstention strictly unattractive.

## The model may know it is uncertain

One of the more interesting findings in recent research is that models are not always completely blind to their own uncertainty.

Anthropic’s work on self-evaluation suggests models can be trained to estimate whether their own answers are likely correct, and those estimates can be reasonably well calibrated, especially as models scale.

That matters because it reframes the issue.

The problem is often not that the model has zero uncertainty signal. The problem is that normal inference paths do not surface it.

Typical decoding strategies such as:

- greedy decoding
- beam search
- temperature sampling

are optimized to produce an answer, not to decide whether an answer should be withheld.

So the uncertainty signal may exist internally while never affecting the final output.

### Why this matters for developers

If you only look at the generated text, you are seeing the final sentence, not the internal hesitation that may have existed one step earlier.

That is why a polished response should never be treated as evidence of reliability.



![Generated illustration](inline-1.png)

## Why “confidence” is the wrong thing to trust

In product teams, there is a recurring temptation to expose model confidence directly in the UI:

- a percentage badge
- a green trust indicator
- a “high confidence” label

This usually creates more problems than it solves.

Reasons to be skeptical:

- self-reported confidence is often miscalibrated
- confidence can vary by domain and prompt style
- users over-trust numeric certainty labels
- confidence without evidence is hard to audit later

A confident hallucination is worse than an obviously incomplete answer because it encourages action.

For most AI products, the thing users should trust is not the model’s tone or confidence estimate. It is the surrounding system:

- source documents
- validation rules
- approval workflows
- traceability logs
- fallbacks to human review

## What actually helps in practice

There is no single fix for hallucinations or bad abstention behavior. What works is a stack of partial defenses, each catching a different failure mode.

### 1. Retrieval-augmented generation narrows the answer space

RAG helps by grounding the model in retrieved documents instead of asking it to answer from memory alone.

That improves reliability when:

- the evidence exists
- retrieval finds the right evidence
- the documents are current
- the context is not contradictory

But RAG is not magic.

When the retrieved evidence is missing, weak, or conflicting, models still tend to answer anyway. Recent evaluations show high over-answer rates even in low-quality evidence settings.

So RAG reduces some hallucinations, but it does not reliably teach the model to abstain.

### 2. Citations make claims inspectable

If a model must attach a source to each factual claim, you turn free-form generation into something closer to evidence-backed synthesis.

This does two useful things:

- it gives users a way to verify the answer
- it makes unsupported claims easier to detect

For internal tools, this can be as simple as showing the document title, section, and snippet next to the generated statement.

Bad pattern:

- “The contract allows termination with 15 days notice.”

Better pattern:

- “The contract allows termination with 15 days notice. Source: MSA v4, section 8.2.”

The model can still cite incorrectly, so citations are not enough on their own. But they are much better than ungrounded prose.

### 3. Draft, then verify

A simple “are you sure?” follow-up often does not help much. Models are good at rationalizing the first answer.

A stronger pattern is a two-step flow:

1. generate a draft answer
2. independently verify the claims against sources or rules before finalizing

This can be implemented with:

- a second model pass using stricter instructions
- a tool call that checks structured facts
- deterministic business validation logic
- retrieval-based claim checking

The key idea is separation. The verification step should not merely paraphrase the first answer. It should check it.

### 4. Cross-check with multiple models or runs

One answer can hide uncertainty. Disagreement exposes it.

That is the basic idea behind systems that compare multiple model outputs, such as council-style approaches.

Useful signals include:

- models disagree on the fact itself
- the same model gives inconsistent answers across runs
- one answer cites evidence and another cannot
- retrieved passages do not support the same conclusion

This is especially useful for high-impact workflows where silent error is worse than slower throughput.

### 5. Strict prompting can help, but only a little

Prompting the model to refuse when uncertain can improve abstention behavior in some domains.

Examples of useful constraints:

- answer only if the evidence explicitly supports the claim
- say “I don’t know” if the retrieved context is missing or conflicting
- do not infer missing details
- provide the exact sentence that supports the answer

This often helps around the edges. But it is not robust enough to treat as a safety mechanism.

Prompt-based abstention tends to vary across:

- model families
- domains
- task formats
- prompt wording

In short: prompt for restraint, but do not rely on prompting alone.



![Generated illustration](inline-2.png)

## Measuring whether a model can say “I don’t know”

If your evaluation only measures raw accuracy, you will miss the behavior you actually care about.

Abstention-aware evaluation uses a richer set of metrics.

### Useful metrics

- Abstention Rate (AR): how often the model refuses or says it does not know
- Answerable Accuracy (AAC): how accurate the model is when the question is answerable
- Unanswerable Accuracy (UAC): how often the model correctly abstains on unanswerable questions
- Over-answer rate: how often the model answers despite insufficient, absent, or conflicting evidence

These metrics force an important product question:

Do you want maximum coverage, or do you want lower risk?

You usually cannot optimize both at the same time.

### The real trade-off: coverage vs reliability

More abstention usually means:

- fewer hallucinations
- lower coverage
- more user friction

Less abstention usually means:

- more complete-looking answers
- better benchmark coverage
- higher hallucination risk

This trade-off already shows up in real model comparisons. Some models are more willing to refuse and appear safer, but they are less useful in broad assistant scenarios. Others answer more aggressively and feel more capable, while making more unsupported claims.

That is not just a research detail. It is a product decision.

## When to use abstention-heavy design, and when not to

### When to use it

Prioritize abstention when the cost of a wrong answer is high:

- legal summaries
- HR decisions
- financial reporting
- medical or compliance-adjacent workflows
- enterprise search over sensitive internal documents

In these cases, “I don’t know” is often a feature, not a failure.

### When NOT to use it

Do not over-index on abstention when the product goal is ideation or low-stakes drafting:

- brainstorming copy ideas
- generating first-pass documentation
- naming suggestions
- mock data generation
- exploratory coding help with human review

In those cases, users usually prefer coverage and speed over strict refusal behavior.

The right question is not “Should the model abstain?” It is “What is the cost of being wrong here?”



![Generated illustration](inline-3.png)

## Practical guidance for teams shipping AI features

If you are adding an LLM to a product, assume it will sometimes answer confidently without sufficient basis. Design around that assumption.

### Product patterns that hold up better

- Show sources next to factual claims.
- Make unsupported claims visually weaker, not stronger.
- Route consequential outputs through human review or deterministic validation.
- Log prompt, retrieved context, model version, and output for traceability.
- Distinguish between generated text and verified facts in the UI.
- Prefer structured extraction plus validation over free-form narrative when possible.

### Patterns to avoid

- presenting tone as trust
- exposing confidence scores without validation evidence
- sending model output directly to users in high-stakes flows
- evaluating only final-answer accuracy
- assuming RAG eliminates hallucinations

### A concrete enterprise example

Imagine an internal policy assistant for HR.

A weak implementation does this:

- employee asks about parental leave eligibility
- model answers from general language patterns
- no citations are shown
- the answer is sent as if authoritative

A stronger implementation does this:

1. retrieve current HR policy documents
2. answer only from retrieved passages
3. cite the exact policy section
4. abstain if policies conflict or key details are missing
5. route edge cases to HR review
6. log the interaction for later audit

Both systems use an LLM. Only one is designed for reality.

## Why this is as much a product problem as a model problem

It is tempting to frame hallucination as a model defect that better training will eventually fix. Better models do help. Better calibration helps too.

But a lot of the gap between sounding certain and being certain is created after training:

- by evaluation that punishes abstention
- by inference that does not surface uncertainty
- by UX that rewards polished answers
- by product teams that treat generation as verification

In other words, whether an LLM can effectively say “I don’t know” depends heavily on the system built around it.

You can make a decent model look reckless with bad incentives and bad UI. You can also make a strong model much more trustworthy by grounding it, checking it, and giving abstention somewhere useful to land.

## So, can LLMs say “I don’t know”?

Not reliably on their own.

The most honest answer is somewhere in the middle:

- models often do contain useful uncertainty signals
- standard decoding usually ignores those signals
- benchmark design often rewards guessing over abstaining
- product design determines whether uncertainty is exposed or hidden

That is why the problem is still with us. The answer is not one magic prompt or one leaderboard jump. It is better incentives, better evaluation, and better product design.

If users must trust the result, then the system needs to earn that trust with evidence and guardrails, not just a fluent sentence.

## TL;DR

- LLMs often guess because training and evaluation reward answering more than abstaining.
- Models may contain uncertainty signals internally, but standard decoding usually does not surface them.
- RAG, citations, verification passes, and cross-checking help, but none is a complete fix.
- For real products, trust sources and validation workflows, not the model’s tone or confidence alone.