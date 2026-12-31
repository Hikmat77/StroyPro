#!/usr/bin/env bash
# Полная проверка живого API: вход → приход → продажа (нақд + Alif + қарз) → повтор → оплата долга → отмена
# → закрытие кассы → отчёты. Все ожидаемые цифры посчитаны вручную и сравниваются до дирама.
#
#   1) dotnet run --project backend/src/WebApi      (с Seed:Demo=true)
#   2) bash docs/api-check.sh                        (или: bash docs/api-check.sh http://localhost:5211)
#
# Скрипт создаёт свои записи и ЗАКРЫВАЕТ кассу за сегодня, поэтому работает только с localhost.
# Логины берёт из appsettings.Development.json и никуда их не печатает. Нужен только python.
set -euo pipefail
cd "$(dirname "$0")/.."
PY=$(command -v python3 || true); [ -n "$PY" ] && "$PY" -c "" 2>/dev/null || PY=python
exec "$PY" -X utf8 - "${1:-http://localhost:5211}" <<'PYTHON'
import json, sys, uuid, urllib.request, urllib.error
from concurrent.futures import ThreadPoolExecutor
from decimal import Decimal as D

base = sys.argv[1].rstrip('/')
if not base.startswith(('http://localhost:', 'http://127.0.0.1:')):
    sys.exit('Только localhost: скрипт создаёт записи и закрывает кассу')
config = json.load(open('backend/src/WebApi/appsettings.Development.json', encoding='utf-8-sig'))
seed, admin_seed = config['Seed'], config['AdminSeed']
CASH, ALIF = 1, 2
failed = passed = 0

def call(method, path, body=None, token=None):
    headers = {'Content-Type': 'application/json'}
    if token:
        headers['Authorization'] = 'Bearer ' + token
    data = None if body is None else json.dumps(body, default=float).encode()
    request = urllib.request.Request(f'{base}/api/v1/{path}', data=data, method=method, headers=headers)
    try:
        with urllib.request.urlopen(request, timeout=30) as response:
            status, text = response.status, response.read()
    except urllib.error.HTTPError as error:
        status, text = error.code, error.read()
    return status, json.loads(text, parse_float=D, parse_int=int) if text else {}

def check(name, actual, expected):
    global failed, passed
    ok = actual == expected
    passed, failed = passed + ok, failed + (not ok)
    print(('✅' if ok else '❌'), name, '' if ok else f'— омад {actual}, лозим {expected}')

def ok(name, result, status):
    check(f'{name} → {status}', result[0], status)
    if result[0] >= 400 and status < 400:
        sys.exit(f"Минбаъд давом додан мумкин нест: {result[1].get('message')}")
    return result[1].get('data')

def login(phone, password):
    return ok(f'Вуруд {phone}', call('POST', 'auth/login', {'phone': phone, 'password': password}), 200)['token']

def new_id():
    return str(uuid.uuid4())

print('— Вуруд ва нақшҳо')
admin = login(admin_seed['Phone'], admin_seed['Password'])
manager = login('+992900000002', seed['DemoPassword'])
seller = login('+992900000003', seed['DemoPassword'])
ok('Бе токен', call('GET', 'products'), 401)
ok('Фурӯшанда ҳисоботро намебинад', call('GET', 'reports/dashboard', token=seller), 403)

def state():
    dash = ok('Дашборд', call('GET', 'reports/dashboard', token=admin), 200)
    report = ok('Ҳисоботи имрӯз', call('GET', 'reports/period', token=admin), 200)
    preview = ok('Касса', call('GET', 'day-close/preview', token=admin), 200)
    received = {r['paymentAccountId']: r['total'] for r in report['received']}
    return {
        'revenue': report['revenue'], 'sales': report['salesCount'], 'voided': report['voidedCount'],
        'gross': report['grossProfit'], 'net': report['netProfit'], 'expenses': report['expenses'],
        'new debts': report['newDebts'], 'debt payments': report['debtPayments'], 'purchases': report['purchasesTotal'],
        'cash received': received[CASH], 'alif received': received[ALIF], 'drawer': preview['expectedCash'],
        'dashboard drawer': dash['cashInDrawer'], 'dashboard revenue': dash['today']['revenue'],
        'dashboard gross': dash['today']['grossProfit'],
        'customer debts': dash['customerDebtTotal'], 'supplier debts': dash['supplierDebtTotal'],
    }

before = state()

print('— Приход: 10 × 60 + 5 × 66 → нархи миёна 62')
mark = new_id()[:8]
category = ok('Гурӯҳҳо', call('GET', 'categories', token=admin), 200)[0]['id']
supplier = ok('Таъминкунанда', call('POST', 'suppliers', {'name': f'Санҷиш {mark}'}, admin), 201)['id']
customer = ok('Муштарӣ', call('POST', 'customers', {'fullName': f'Санҷиш {mark}'}, seller), 201)['id']
ok('Пул ба касса', call('POST', 'cash-movements', {'clientId': new_id(), 'type': 'In', 'amount': 1000, 'note': 'Санҷиш'}, admin), 201)
purchase = {'clientId': new_id(), 'supplierId': supplier, 'items': [{'newProduct': {'name': f'Моли санҷишӣ {mark}',
            'categoryId': category, 'unit': 'Piece', 'salePrice': 100, 'minPrice': 80}, 'quantity': 10, 'unitCost': 60}],
            'payments': [{'paymentAccountId': CASH, 'amount': 200}, {'paymentAccountId': ALIF, 'amount': 100}]}
first = ok('Приход бо моли нав ва қарз', call('POST', 'purchases', purchase, admin), 201)
again = ok('Такрори ҳамон приход', call('POST', 'purchases', purchase, admin), 200)
check('Приход дубора сабт нашуд', again['id'], first['id'])
check('Қарзи мо аз приход', first['debtAmount'], 300)
product = first['items'][0]['productId']
ok('Приходи дуюм', call('POST', 'purchases', {'clientId': new_id(), 'supplierId': supplier,
   'items': [{'productId': product, 'quantity': 5, 'unitCost': 66}], 'payments': [{'paymentAccountId': CASH, 'amount': 330}]}, admin), 201)
card = ok('Мол', call('GET', f'products/{product}', token=admin), 200)
check('Бақия ва нархи миёна', (card['quantity'], card['averageCost']), (15, 62))

print('— Фурӯш: 3 × 95 − 5 = 280 = нақд 100 + Alif 80 + қарз 100')
def order(quantity, price, payments, **extra):
    return {'clientId': new_id(), 'items': [{'productId': product, 'quantity': quantity, 'unitPrice': price}],
            'payments': [{'paymentAccountId': a, 'amount': m} for a, m in payments], **extra}

mixed = order(3, 95, [(CASH, 100), (ALIF, 80)], discount=5, customerId=customer, debt={'amount': 100})
sale = ok('Фурӯш бо пардохти омехта', call('POST', 'sales', mixed, seller), 201)
check('Ҷамъ, пардохт, қарз', (sale['total'], sale['paidTotal'], sale['debtAmount']), (280, 180, 100))
check('Фурӯшанда нархи харидро намебинад', sale['items'][0]['costPrice'], None)
check('Такрори ҳамон фурӯш', ok('Такрор', call('POST', 'sales', mixed, seller), 200)['id'], sale['id'])
ok('Пардохт ба ҷамъ баробар нест', call('POST', 'sales', order(1, 100, [(CASH, 99)]), seller), 400)
ok('Аз ҳадди ақал паст бе PIN', call('POST', 'sales', order(1, 70, [(CASH, 70)]), seller), 400)
cheap = ok('Аз ҳадди ақал паст бо PIN', call('POST', 'sales', order(1, 70, [(CASH, 70)], approverPin=seed['ManagerPin']), seller), 201)
check('Кӣ иҷозат дод, сабт шуд', bool(cheap['approvedByName']), True)
with ThreadPoolExecutor(2) as pool:
    pair = [ok('Фурӯши якҷоя', r, 201) for r in pool.map(lambda _: call('POST', 'sales', order(1, 100, [(CASH, 100)]), seller), range(2))]
check('Рақамҳо такрор нашуданд', len({p['number'] for p in pair}), 2)

print('— Бекор кардан ва пардохти қарз')
wrong = ok('Фурӯши хато', call('POST', 'sales', order(2, 100, [(CASH, 200)]), seller), 201)['id']
ok('Фурӯшанда бекор карда наметавонад', call('POST', f'sales/{wrong}/void', {'reason': 'Хато'}, seller), 403)
ok('Мудир бекор кард', call('POST', f'sales/{wrong}/void', {'reason': 'Хато'}, manager), 200)
ok('Бори дуюм бекор', call('POST', f'sales/{wrong}/void', {'reason': 'Хато'}, manager), 409)
ok('Зиёда аз қарз бе тасдиқ', call('POST', f'customers/{customer}/payments', {'clientId': new_id(), 'paymentAccountId': CASH, 'amount': 1000}, seller), 409)
payment = {'clientId': new_id(), 'paymentAccountId': CASH, 'amount': 40}
ok('Пардохти қарз 40', call('POST', f'customers/{customer}/payments', payment, seller), 201)
ok('Такрори ҳамон пардохт', call('POST', f'customers/{customer}/payments', payment, seller), 200)
check('Қарзи муштарӣ', ok('Муштарӣ', call('GET', f'customers/{customer}', token=seller), 200)['balance'], 60)
ok('Ба таъминкунанда 50', call('POST', f'suppliers/{supplier}/payments', {'clientId': new_id(), 'paymentAccountId': ALIF, 'amount': 50}, admin), 201)
category = ok('Намудҳои хароҷот', call('GET', 'expenses/categories', token=manager), 200)[0]['id']
ok('Хароҷот 25', call('POST', 'expenses', {'clientId': new_id(), 'expenseCategoryId': category, 'paymentAccountId': CASH, 'amount': 25}, manager), 201)
ok('Ака 300 гирифт', call('POST', 'cash-movements', {'clientId': new_id(), 'type': 'Out', 'amount': 300, 'note': 'Санҷиш'}, admin), 201)

print('— Пули ака: пул аз касса танҳо як бор кам мешавад')
def drawer():
    return ok('Касса', call('GET', 'day-close/preview', token=admin), 200)['expectedCash']

owner = next(a['id'] for a in ok('Ҳисобҳо', call('GET', 'payment-accounts', token=admin), 200) if a['outgoingOnly'])
was = drawer()
extra = ok('Приход аз «Пули ака»', call('POST', 'purchases', {'clientId': new_id(), 'supplierId': supplier,
   'items': [{'productId': product, 'quantity': 5, 'unitCost': 90}],
   'payments': [{'paymentAccountId': owner, 'amount': 300}, {'paymentAccountId': CASH, 'amount': 50}]}, admin), 201)
check('Аз касса танҳо 50 рафт', was - drawer(), 50)
ok('Муштарӣ ба «Пули ака» дода наметавонад', call('POST', 'sales', order(1, 100, [(owner, 100)]), seller), 400)

print('— Бекор кардани приход ва хароҷот (рақамҳои поён набояд тағйир ёбанд)')
ok('Мудир приходро бекор карда наметавонад', call('POST', f"purchases/{extra['id']}/void", {'reason': 'Хато'}, manager), 403)
ok('Бе сабаб', call('POST', f"purchases/{extra['id']}/void", {'reason': ''}, admin), 400)
ok('Соҳиб бекор кард', call('POST', f"purchases/{extra['id']}/void", {'reason': 'Хато'}, admin), 200)
ok('Бори дуюм', call('POST', f"purchases/{extra['id']}/void", {'reason': 'Хато'}, admin), 409)
check('50 ба касса баргашт', drawer(), was)
card = ok('Мол', call('GET', f'products/{product}', token=admin), 200)
check('Нархи миёна мисли пеш', card['averageCost'], 62)
expense = ok('Хароҷоти хато', call('POST', 'expenses', {'clientId': new_id(), 'expenseCategoryId': category, 'paymentAccountId': CASH, 'amount': 77}, manager), 201)['id']
ok('Бекор шуд', call('POST', f'expenses/{expense}/void', {'reason': 'Хато'}, manager), 200)
ok('Бори дуюм', call('POST', f'expenses/{expense}/void', {'reason': 'Хато'}, manager), 409)
check('Касса мисли пеш', drawer(), was)

print('— Мол бе нархи харид')
def without_cost():
    return ok('Ҳисоботи молҳо', call('GET', 'reports/products', token=admin), 200)['withoutCostCount']

count = without_cost()
nut = ok('Гайка бе нарх', call('POST', 'products', {'name': f'Гайка {mark}', 'categoryId': 1, 'unit': 'Piece',
         'salePrice': 0.2, 'minPrice': 0.15, 'openingQuantity': 100}, admin), 201)['id']
check('Дар рӯйхат пайдо шуд', without_cost(), count + 1)
ok('Мудир нарх монда наметавонад', call('PUT', f'products/{nut}/cost', {'cost': 0.135}, manager), 403)
check('Нарх бо 4 рақам', ok('Соҳиб нарх монд', call('PUT', f'products/{nut}/cost', {'cost': 0.135}, admin), 200)['averageCost'], D('0.135'))
check('Аз рӯйхат рафт', without_cost(), count)

print('— Ҳисобот: чӣ қадар тағйир ёфт')
after = state()
expected = {
    'revenue': 550,           # 280 + 70 + 100 + 100
    'sales': 4, 'voided': 1,
    'gross': 178,             # (280 − 186) + (70 − 62) + 2 × (100 − 62)
    'net': 153, 'expenses': 25, 'new debts': 100, 'debt payments': 40, 'purchases': 930,
    'cash received': 410,     # 100 + 70 + 200 + 200 − 200 + 40
    'alif received': 80,
    'drawer': 555,            # 1000 − 200 − 330 + 410 − 25 − 300
    'dashboard drawer': 555, 'dashboard revenue': 550, 'dashboard gross': 178,
    'customer debts': 60, 'supplier debts': 250,
}
for key, value in expected.items():
    check(key, after[key] - before[key], value)
check('Бақияи мол: 15 − 3 − 1 − 2', ok('Мол', call('GET', f'products/{product}', token=admin), 200)['quantity'], 9)
check('Мудир фоидаро намебинад', ok('Ҳисобот', call('GET', 'reports/period', token=manager), 200)['grossProfit'], None)

print('— Пӯшидани касса')
preview = ok('Касса', call('GET', 'day-close/preview', token=manager), 200)
day, counted = preview['shopDate'], preview['expectedCash']
if preview['isClosed']:
    print('ℹ️ Имрӯз аллакай пӯшида шудааст, танҳо ислоҳро месанҷем')
else:
    close = ok('Касса пӯшида шуд', call('POST', 'day-close', {'countedCash': counted - 5}, manager), 201)
    check('Камомад 5', (close['expectedCash'], close['difference']), (counted, -5))
ok('Бори дуюм', call('POST', 'day-close', {'countedCash': counted}, manager), 409)
ok('Мудир ислоҳ карда наметавонад', call('PUT', f'day-close/{day}', {'countedCash': counted, 'note': 'x'}, manager), 403)
fixed = ok('Соҳиб ислоҳ кард', call('PUT', f'day-close/{day}', {'countedCash': counted, 'note': 'Дубора ҳисоб шуд'}, admin), 200)
check('Фарқият', fixed['difference'], 0)

print('— Анбор')
stock = ok('Санҷиши анбор', call('GET', 'admin/stock/verify', token=admin), 200)
check('Фарқияти анбор', (stock['isOk'], len(stock['mismatches'])), (True, 0))

print(f"\n{'✅ ҲАМА ДУРУСТ' if not failed else '❌ ХАТО ҲАСТ'}: {passed} дуруст, {failed} хато, {stock['productsChecked']} мол санҷида шуд")
sys.exit(1 if failed else 0)
PYTHON
