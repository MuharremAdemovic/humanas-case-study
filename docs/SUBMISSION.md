# Submission write-up

## 1. The gaps you filled in

The brief left three things unspecified: required vs. optional fields, whether repeat links are reused or reissued, and the shape of the shareable ID. Walk us through the calls you made on each, and why.

*Your answer:*

I made the following decisions:

* **Required fields:** `name`, `headline`, and `skills` are all required. I did not add optional fields because the profile's main purpose is to be shared. A profile without a headline or skills would provide little useful information when shared.
* **Repeat links:** Every `POST /profiles` creates a new profile and generates a new shareable ID. I do not attempt to merge profiles based on matching names because, without authentication or an email address, there is no reliable way to know whether two requests belong to the same person.
* **Shareable ID:** I use a 10-character ID generated from a custom 57-character alphabet using `RandomNumberGenerator`. This gives approximately 58 bits of entropy while keeping the URL short and avoiding visually confusing characters such as `0/O` and `1/l/I`.

I also added validation for field lengths and skill count, normalized whitespace, removed duplicate skills, and return validation errors in a consistent `application/problem+json` format.

The shareable profile endpoint is intentionally treated as a **capability link**: anyone who has the link can view the profile. To prevent accidental search-engine indexing, `/p/{id}` returns both `noindex, nofollow` metadata and an `X-Robots-Tag` header.

## 2. What's next

If you had one more day on this, what's the first thing you'd do, and why that thing first?

*Your answer:*

The first thing I would add is an **edit/revoke token** returned when a profile is created.

Currently, a shareable link is effectively permanent: there is no way for its owner to update or revoke the profile. An edit/revoke token would allow the owner to correct mistakes, update their profile, or invalidate a link that was shared accidentally.

I would prioritize this before moving to a database or adding search/pagination because it introduces an ownership and lifecycle mechanism that cannot be cleanly added retroactively to profiles created without such a token.

After that, I would add rate limiting to `POST /profiles`, followed by moving the file-based store to SQLite as the number of profiles grows.

## 3. AI tools

Did you use AI tools while building this (Copilot, ChatGPT, Claude, etc.)? If yes — what did you use them for, and was there anything an AI suggested that you changed or rejected, and why? If no, that's fine — just say so.

*Your answer:*

Yes — I used **Claude Code**.

I used it mainly for code review, endpoint implementation, HTML rendering, tests, and Swagger integration. I personally made the main data-model and storage decisions, including file persistence, generating a new ID for every profile, and the ID alphabet and length.

The AI-assisted review helped identify several issues that I then verified and fixed myself, including a missing `using`, an incorrectly configured solution that could report a successful build without actually compiling the projects, missing field-length limits, and a validation gap where `skills: [""]` could result in an empty skill list.

I also rejected or changed several suggestions/details after testing. For example, I fixed double HTML encoding in the generated `<title>`, added validation inside the store rather than relying only on endpoint validation, and pinned a vulnerable transitive `Microsoft.OpenApi` dependency to a safe version.

My approach was to treat AI output as a second pair of eyes rather than as authoritative code: I ran and tested the suggested changes and kept only the changes I could verify.

## 4. Optional — skip freely, no penalty either way

If Humanas had to onboard 10,000 new profiles overnight and only had capacity to manually review 1% of them, how would you decide which 1%? There's no single right answer here — we're curious how you think, not what you conclude.

*Your answer:*

I would not simply choose a random 1%. I would first use automated rules to remove obvious cases such as duplicate content, injection attempts, malformed data, or suspicious bursts of registrations.

For the remaining profiles, I would prioritize reviews using:

**expected risk = probability of being problematic × impact if problematic**

For example, a profile receiving significant traffic or being used in an important workflow would deserve higher priority than an unused profile with the same probability of containing an issue.

I would still reserve part of the 1% for random sampling. This gives us an unbiased estimate of what the automated system is missing rather than only reviewing profiles that our existing rules already consider suspicious.

Finally, I would feed the review results back into the detection system and monitor whether particular groups of users are disproportionately flagged. I would avoid using subjective signals such as whether a name or career history looks "unusual"; review criteria should be based on objectively verifiable signals wherever possible.
