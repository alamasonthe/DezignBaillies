CREATE SCHEMA sales;
CREATE SCHEMA archive;
CREATE TYPE sales.state AS ENUM ('new', 'paid');
CREATE DOMAIN sales.code AS varchar(12) NOT NULL;

CREATE TABLE sales.customers
(
    id integer GENERATED ALWAYS AS IDENTITY CONSTRAINT pk_customers PRIMARY KEY,
    code sales.code,
    name varchar(50) NOT NULL,
    dropped integer,
    tags text[],
    sponsor_id integer CONSTRAINT fk_sponsor REFERENCES sales.customers
);
ALTER TABLE sales.customers DROP COLUMN dropped;
CREATE TABLE archive.customers
(
    id bigint NOT NULL,
    origin_id integer NOT NULL CONSTRAINT fk_origin REFERENCES sales.customers (id)
);
CREATE TABLE sales.orders
(
    number integer NOT NULL,
    year smallint NOT NULL,
    price numeric(10, 2) NOT NULL,
    tax numeric GENERATED ALWAYS AS (price * 0.2) STORED,
    state sales.state,
    customer_id integer CONSTRAINT fk_customer REFERENCES sales.customers,
    created_at timestamp(3) with time zone NOT NULL,
    CONSTRAINT pk_orders PRIMARY KEY (year, number)
) PARTITION BY RANGE (year);
CREATE TABLE sales.orders_2025 PARTITION OF sales.orders FOR VALUES FROM (2025) TO (2026);
CREATE TABLE sales."Order ""lines"
(
    order_number integer NOT NULL,
    order_year smallint NOT NULL,
    CONSTRAINT fk_lines_orders FOREIGN KEY (order_year, order_number) REFERENCES sales.orders (year, number)
);
CREATE UNLOGGED TABLE public."Customers" (id integer);

CREATE FOREIGN DATA WRAPPER nothing;
CREATE SERVER elsewhere FOREIGN DATA WRAPPER nothing;
CREATE FOREIGN TABLE archive.remote (id integer) SERVER elsewhere;

-- Objects of an extension: "plpgsql" is the only one that every installation contains.
CREATE TABLE public.of_extension (id integer PRIMARY KEY);
CREATE VIEW public.view_of_extension AS SELECT 1 AS one;
CREATE FUNCTION public.function_of_extension() RETURNS integer LANGUAGE sql AS 'SELECT 1';
ALTER EXTENSION plpgsql ADD TABLE public.of_extension;
ALTER EXTENSION plpgsql ADD VIEW public.view_of_extension;
ALTER EXTENSION plpgsql ADD FUNCTION public.function_of_extension();
CREATE TABLE public.uses_extension (id integer CONSTRAINT fk_extension REFERENCES public.of_extension);

CREATE VIEW sales.customer_names WITH (security_barrier) AS SELECT name, code, id * 2 AS twice FROM sales.customers;
CREATE MATERIALIZED VIEW sales.totals AS SELECT year, sum(price) AS total FROM sales.orders GROUP BY year;

CREATE PROCEDURE sales.add_order(code sales.code, INOUT number integer, integer, numeric(10, 2), OUT state sales.state)
LANGUAGE plpgsql AS $$
BEGIN
    -- It's a comment.
    number := number + 1;
END
$$;
