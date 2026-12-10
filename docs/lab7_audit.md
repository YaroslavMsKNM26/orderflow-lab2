# Аудит здоров’я наборів тестів — варіант 11

Номери S1–S18 — за переліком запахів у теоретичних відомостях. Стовп: R — захист від регресій, F — стійкість до рефакторингу, S — швидкий зворотний зв’язок, M — супроводжуваність.

| Запах | Проєкт | Тест | Доказ | Стовп | Рішення |
|---|---|---|---|---|---|
| S7 Нестабільний тест; S9 Логіка в тесті | Integration.Tests | Two_dispatches_… | `while (Carrier.Holding < 2 && DateTime.UtcNow < waited) await Task.Delay(10);` | F (S7), M (S9) | виправлено (2edf0d9) |
| S7 Нестабільний тест | Integration.Tests | CreateOrder (Object Mother) | `Random.Shared.Next(10, 100)` у номері замовлення | F | виправлено (e8d1cba) |
| S2 Незрозуміле твердження | Domain.Tests | An_order_costs_its_subtotal_… | `_ = order;` — назва рядка не потрапляє в повідомлення | R | виправлено (de917c4) |
| S4 Таємничий гість | Quote.SuiteC | усі 7 тестів | id товарів 1, 6, 8, 10, 12 і «Bob не на першому замовленні» з SeedData | M | залишено |
| S2 Слабке твердження | Smoke | Customer_can_log_in_and_see_own_orders | `total > 0` | R | залишено (димовий тест — базова перевірка) |
| S1 Надмірне дублювання | Dispatch.Tests, Application.Tests | OrderOf / AddOrder / Totals_take_the_tier_… | замовлення збирається вручну в трьох місцях | M | залишено |
| S9 Логіка в тесті | Domain.Tests | VatSchemeContractTests.SchemesAndAmounts | `foreach` у статичному члені | M | залишено (будує дані, не тест) |
| S9 Логіка в тесті | Integration.Tests | CreateOrder | `if (status >= OrderStatus.Paid)` — рахунок лише для оплачених | M | залишено (помічник, не тест) |
