# Звіт про крихкість — OrderService, OrderFlow 1.5, варіант 11 (B5, O1)

Поставлений набір — тег `lab6-as-received` (17 тестів, Moq). Мій набір — `main` після завдання 4 (18 тестів: фейкове сховище, шпигун, фіксований годинник).

| Зміна | Поставлений набір | Мій набір |
|---|---|---|
| R1 перейменування трьох приватних методів | The_core_method_merges_a_repeated_product_into_the_existing_line (NullReferenceException) | зелений |
| R2 клієнт — перед циклом запасів | Placing_talks_to_the_store_the_gateway_and_the_store_again_in_that_order (MockException: SendAsync 0 разів) | зелений |
| R3 пошук наявного рядка перед пошуком товару | The_same_product_twice_is_looked_up_twice_and_merged_into_one_line (MockException: GetProductAsync 1 раз замість 2) | зелений |
| R4 PromoAppliesAsync делегує до приватного | Paying_issues_the_invoice_with_the_discount_the_service_says_applies (NotSupportedException: Unsupported expression) | зелений |
| O1 тіло листа-підтвердження в приватному методі | зелений | зелений |
| Мій: відновлення запасу при скасуванні в приватному методі | зелений | зелений |
| B5 повторний товар замінює кількість | The_core_method_merges…; The_same_product_twice_is_looked_up_twice… (Expected 5, found 3) | The_same_product_twice_is_merged_into_one_line (Expected 5, found 3) |

Тривалості (Duration): поставлений набір 451–676 ms; мій набір 149–446 ms (той самий контейнер, ті самі запуски).
