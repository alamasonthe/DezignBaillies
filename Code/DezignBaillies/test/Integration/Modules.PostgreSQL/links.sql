CREATE SCHEMA sales;
CREATE TABLE public.customers (id integer PRIMARY KEY, name text);
CREATE TABLE public.orders (id integer PRIMARY KEY, customer_id integer REFERENCES public.customers, total numeric);
CREATE TABLE sales.customers (id integer PRIMARY KEY, name text);
CREATE SEQUENCE public.numbers;

CREATE FUNCTION public.twice(value integer) RETURNS integer LANGUAGE sql RETURN value * 2;
CREATE FUNCTION public.twice(value numeric) RETURNS numeric LANGUAGE sql RETURN value * 2;
CREATE FUNCTION public.count_orders(customer integer) RETURNS bigint LANGUAGE sql
BEGIN ATOMIC
    SELECT count(*) FROM public.orders WHERE customer_id = customer AND public.twice(id) > 0;
END;
CREATE FUNCTION public.text_body() RETURNS bigint LANGUAGE sql AS 'SELECT count(*) FROM public.orders';
CREATE FUNCTION public.block_body() RETURNS trigger LANGUAGE plpgsql AS $$ BEGIN DELETE FROM public.orders; RETURN NEW; END $$;
CREATE FUNCTION public.add_total(state numeric, value numeric) RETURNS numeric LANGUAGE sql RETURN COALESCE(state, 0) + value;
CREATE AGGREGATE public.total(numeric) (SFUNC = public.add_total, STYPE = numeric);

CREATE VIEW public.direct AS SELECT c.id, c.name, o.total FROM public.customers c JOIN public.orders o ON o.customer_id = c.id;
CREATE VIEW sales.names AS SELECT name FROM sales.customers;
CREATE VIEW public.nested AS SELECT d.name FROM public.direct d JOIN sales.names n ON n.name = d.name WHERE EXISTS (SELECT 1 FROM sales.customers);
CREATE VIEW public.constant AS SELECT 1 AS one, nextval('public.numbers') AS number;
CREATE VIEW public.functions AS SELECT public.twice(1) AS a, public.twice(1.5) AS b, public.count_orders(1) AS c;
CREATE VIEW public.catalog AS SELECT table_name FROM information_schema.tables;
CREATE MATERIALIZED VIEW public.stored AS SELECT public.total(total) AS total FROM public.orders;
CREATE VIEW public.of_stored AS SELECT total FROM public.stored;
CREATE RECURSIVE VIEW public.recursion (n) AS SELECT id FROM public.orders UNION ALL SELECT n + 1 FROM recursion WHERE n < 5;

CREATE VIEW public.counts_only AS SELECT count(*) AS total FROM public.orders;
CREATE VIEW public.everything AS SELECT o.*, c.id * 2 AS twice FROM public.orders o JOIN public.customers c ON c.id = o.customer_id ORDER BY o.total;
CREATE VIEW public.whole_rows AS SELECT to_json(o) AS row, o.id FROM public.orders o;

CREATE PROCEDURE public.atomic(customer integer) LANGUAGE sql
BEGIN ATOMIC
    INSERT INTO sales.customers SELECT id, name FROM public.direct WHERE id = customer;
    UPDATE public.orders SET total = public.count_orders(customer);
END;
CREATE PROCEDURE public.block() LANGUAGE plpgsql AS $$ BEGIN CALL public.atomic(1); END $$;
