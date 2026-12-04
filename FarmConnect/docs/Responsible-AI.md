# FarmConnect: Responsible AI note (M4)

## What the AI parts are
| Part | What it really does |
|---|---|
| 📊 Market Advisor | Fixed calculations (averages, trend, transport estimate) over stored prices. **Not machine learning and not a forecast.** |
| 💬 Help Assistant | Searches the FarmConnect guide PDFs; an optional Microsoft Foundry model words the answer from the retrieved text only. |
| 🤖 Foundry agent | `FarmConnect Market Advisor`. Chooses between two MCP tools and explains the results. |

## What the agent can access
| Area | FarmConnect policy |
|---|---|
| Data access | Historical market prices, produce names, estimated transport results and the approved FarmConnect guides |
| Personal information | Only the farmer linked to the API key; the tools return no buyer or farmer contact details |
| Market recommendations | Based only on available historical records |
| Predictions | Not guaranteed future prices |
| Order creation | No tool exists. Orders are placed by a person in the app |
| Bid acceptance | No tool exists. The farmer must do it in the app |
| Recommendation saving | Requires the farmer's confirmation |
| Financial information | No tool reads orders, earnings or expenses |

## Tools and approvals
| MCP tool | Effect | Approval |
|---|---|---|
| `get_market_price_analysis` | Read only | Foundry approval set to *always* for the demo |
| `generate_sell_recommendation` (`confirm=false`) | Preview, nothing stored | Foundry approval |
| `generate_sell_recommendation` (`confirm=true`) | Writes one row for that farmer | Farmer says yes **and** Foundry approval |

In the web app, saving needs the **Save** button and then **Yes, save**.

## Safeguards
1. **No invented prices.** Numbers come from the SQL view `vw_PriceHistory`; the browser's numbers are recalculated on the server before saving.
2. **Weak data is shown.** Data age, sample-data label, data-quality level and warnings are returned with every recommendation. No usable data means no recommendation.
3. **No access to other farmers.** Identity comes from the sign-in cookie or the API key on the server. A farmer id in a request is never read. Saved rows are filtered by owner.
4. **No independent actions.** The agent cannot place orders, accept bids, change listings or move money.
5. **Confirmation.** `confirm` defaults to false.
6. **Logging.** Saves and deletes are logged with record id, produce id and channel. Keys, names and phone numbers are not logged.
7. **Secrets.** API and model keys go in user-secrets or Key Vault, never in source control.
8. **Help Assistant limits.** If the guides do not cover a question it says so. The page inserts answers as plain text.

## Known limits (honest list)
- The `confirm` flag is supplied by the caller. The server cannot prove a human said yes; Foundry tool approval is the second check.
- One API key stands for one farmer. A multi-farmer public agent would need per-user sign-in (OAuth).
- Price data in the demo is sample data. Transport partners and rates are demo records and ignore distance.
- A language model can still word an answer badly. Check important facts in the app.
- Chat questions are sent to the configured Foundry model. Do not type personal details.

## Groq general answers (added)
- If a question is not in the FarmConnect guides, the Help page may send **only the typed question** to Groq for a short general answer. No account, order or price data is sent.
- These answers are labelled 🌐 "General AI answer, not from FarmConnect guides". They can be wrong; users are told to ask a local expert for medicine, law, loans and pesticide doses.
- The Groq key is stored in user-secrets / environment variables, never in Git. If no key is set, the app says it cannot find the answer.
