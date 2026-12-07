# Can LLMs Say "I Don't Know"?!

Ask a chatbot for the title of someone's PhD dissertation and it answers instantly and confidently. Ask again and you get a different, equally confident, equally wrong title. OpenAI used exactly this example in its own research on hallucinations: the model's tone gives no hint that it is guessing.

That gap, between how sure a model sounds and how sure it actually is, is why LLMs struggle to say "**I don't know**".

![image-20261207103143641](image-20261207103143641.png)

A 2026 [New England Journal of Medicine Perspective](https://www.nejm.org/doi/full/10.1056/NEJMp2517624) puts a number on that gap in a high-stakes setting. Researchers gave LLMs 300 physician-written clinical vignettes, each containing one fabricated detail. The models accepted and amplified the fabrication 50 to 82 percent of the time. In a related test, slipping a Pokémon character's name into a routine medication list got models to confidently produce dosing instructions for it 90 percent of the time. Most models never said "I don't know".

![image-20261207103625205](image-20261207103625205.png)

*Credits https://www.nejm.org/doi/full/10.1056/NEJMp2517624*

## Why guessing wins

Pretraining learns next-token patterns from huge amounts of text. Common facts and syntax compress well and get more reliable as models scale. An arbitrary fact that only appears once in training, someone's exact birthday for example, does not compress into a pattern at all, so the model still has to output something and it outputs a confident guess.

![image-20261206233914158](image-20261206233914158.png)

Evaluation makes this worse. Most benchmarks score pure accuracy: a wrong answer and "I don't know" both score zero, so guessing is free and abstaining guarantees a loss, exactly like a multiple-choice exam. Models tuned against that incentive learn, correctly, that confident guessing scores better than honesty.

## The signal exists, it just doesn't surface

It is not quite true that models have zero sense of their own uncertainty. Anthropic's research on self-evaluation found models can be trained to predict whether their own answer is likely correct and that this estimate is reasonably well calibrated, especially at larger scale. The problem is that ordinary decoding never checks that internal estimate before printing the answer. The uncertainty is often there, it just never makes it into the output. I suggest reading this article "Language Models (Mostly) Know What They Know" at https://arxiv.org/abs/2207.05221 from Anthropic.

## What actually helps

Grounding answers in retrieved documents narrows what a model can talk about, though it can still blend in things it was not told. Asking for citations turns a claim into something you can check. Having a model draft an answer, then independently verify its own claims before producing a final version, catches more than a simple "are you sure" prompt. Cross-checking several models against each other, the pattern behind tools like LLM Council, surfaces disagreement that one confident answer would hide. None of these are a fix, they are a set of filters that each catch a different slice of the problem.

![ai-question](ai-question.jpg)

## For anyone shipping an AI feature

Never let a model's confidence be the thing your users trust directly. Show sources next to generated claims. Route anything consequential, financial figures, contracts, HR decisions, through a human or your normal validation logic rather than straight to the user. Log the prompt, the context and the model version so a wrong answer is traceable later.

![image-20261206235243079](image-20261206235243079.png)

## Can it say "I don't know"?

Not reliably on its own. The honest answer sits in the middle: the signal for uncertainty is often there inside the model but nothing in standard training or decoding rewards surfacing it. Closing that gap is a product design problem as much as a model problem.
