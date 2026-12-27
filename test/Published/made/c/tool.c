#include "tool.h"
#include <stdlib.h>
#include <string.h>

bool exports_test_tools_shop_offers(tool_list_string_t *items, exports_test_tools_shop_list_offer_t *r, tool_string_t *error) {
	r->ptr = calloc(items->len, sizeof *r->ptr);
	r->len = 0;
	for (size_t i = 0; i < items->len; i++) {
		if (!items->ptr[i].len) { tool_string_dup(error, "an item without a name"); return false; }
		uint32_t price;
		if (!test_tools_host_price(&items->ptr[i], &price)) continue;
		exports_test_tools_shop_offer_t *one = &r->ptr[r->len++];
		one->price = price;
		one->name.len = items->ptr[i].len;
		one->name.ptr = malloc(one->name.len);
		memcpy(one->name.ptr, items->ptr[i].ptr, one->name.len);
	}
	return true;
}
