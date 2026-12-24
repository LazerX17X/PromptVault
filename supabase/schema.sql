-- PromptVault: shared published prompts with owner-only writes
-- Run this once in Supabase Dashboard -> SQL Editor.

create extension if not exists pgcrypto;

create table if not exists public.prompts (
  id uuid primary key default gen_random_uuid(),
  title text not null check (char_length(title) between 1 and 200),
  description text not null default '',
  content text not null check (char_length(content) between 1 and 50000),
  tags text not null default '',
  published boolean not null default false,
  created_at timestamptz not null default now(),
  updated_at timestamptz not null default now()
);

alter table public.prompts enable row level security;

drop policy if exists "Public can read published prompts" on public.prompts;
drop policy if exists "Signed-in users can read published prompts" on public.prompts;
drop policy if exists "Anyone can read published prompts" on public.prompts;
create policy "Anyone can read published prompts"
on public.prompts for select
to anon, authenticated
using (
  published = true
  or (select auth.jwt() ->> 'email') = 'lestadgrabowski120@gmail.com'
);

drop policy if exists "Anyone can publish prompts" on public.prompts;
drop policy if exists "Anyone can submit prompts for review" on public.prompts;
drop policy if exists "Only owner can insert prompts" on public.prompts;
create policy "Controlled prompt submissions"
on public.prompts for insert
to anon, authenticated
with check (
  published = false
  or (select auth.jwt() ->> 'email') = 'lestadgrabowski120@gmail.com'
);

drop policy if exists "Only owner can update prompts" on public.prompts;
create policy "Only owner can update prompts"
on public.prompts for update
to authenticated
using ((select auth.jwt() ->> 'email') = 'lestadgrabowski120@gmail.com')
with check ((select auth.jwt() ->> 'email') = 'lestadgrabowski120@gmail.com');

drop policy if exists "Only owner can delete prompts" on public.prompts;
create policy "Only owner can delete prompts"
on public.prompts for delete
to authenticated
using ((select auth.jwt() ->> 'email') = 'lestadgrabowski120@gmail.com');

grant select on public.prompts to anon, authenticated;
grant insert on public.prompts to anon, authenticated;
grant update, delete on public.prompts to authenticated;

create index if not exists prompts_published_updated_at_idx
on public.prompts (published, updated_at desc);


-- Expose only the aggregate account count; never expose auth.users records.
create or replace function public.get_registered_user_count()
returns bigint
language sql
security definer
set search_path = ''
stable
as $$
  select count(*)::bigint from auth.users;
$$;

revoke all on function public.get_registered_user_count() from public, anon, authenticated;


-- Community reports: visitors can submit reports; only the administrator can read them.
create table if not exists public.prompt_reports (
  id uuid primary key default gen_random_uuid(),
  prompt_id uuid not null references public.prompts(id) on delete cascade,
  reason text not null check (char_length(trim(reason)) between 1 and 300),
  created_at timestamptz not null default now()
);
alter table public.prompt_reports enable row level security;
drop policy if exists "Anyone can submit prompt reports" on public.prompt_reports;
create policy "Anyone can submit prompt reports"
on public.prompt_reports for insert to anon, authenticated
with check (char_length(trim(reason)) between 1 and 300);
drop policy if exists "Only admin can read prompt reports" on public.prompt_reports;
create policy "Only admin can read prompt reports"
on public.prompt_reports for select to authenticated
using ((select auth.jwt() ->> 'email') = 'lestadgrabowski120@gmail.com');
revoke all on public.prompt_reports from public;
grant insert on public.prompt_reports to anon, authenticated;
grant select on public.prompt_reports to authenticated;
create index if not exists prompt_reports_prompt_created_idx
on public.prompt_reports (prompt_id, created_at desc);


-- Prompt reviews and discussion threads (v1.7)
create table if not exists public.prompt_reviews (
  id uuid primary key default gen_random_uuid(),
  prompt_id uuid not null references public.prompts(id) on delete cascade,
  user_id uuid not null references auth.users(id) on delete cascade,
  rating smallint not null check (rating between 1 and 5),
  body text not null check (char_length(trim(body)) between 1 and 5000),
  created_at timestamptz not null default now(),
  updated_at timestamptz not null default now(),
  unique (prompt_id, user_id)
);
create index if not exists prompt_reviews_prompt_created_idx on public.prompt_reviews(prompt_id, created_at desc);

create table if not exists public.review_replies (
  id uuid primary key default gen_random_uuid(),
  review_id uuid not null references public.prompt_reviews(id) on delete cascade,
  parent_reply_id uuid references public.review_replies(id) on delete cascade,
  user_id uuid not null references auth.users(id) on delete cascade,
  body text not null check (char_length(trim(body)) between 1 and 2000),
  created_at timestamptz not null default now(),
  updated_at timestamptz not null default now()
);
create index if not exists review_replies_review_created_idx on public.review_replies(review_id, created_at asc);

create table if not exists public.review_likes (
  review_id uuid not null references public.prompt_reviews(id) on delete cascade,
  user_id uuid not null references auth.users(id) on delete cascade,
  created_at timestamptz not null default now(),
  primary key (review_id, user_id)
);

alter table public.prompt_reviews enable row level security;
alter table public.review_replies enable row level security;
alter table public.review_likes enable row level security;

drop policy if exists "Public can read reviews for published prompts" on public.prompt_reviews;
create policy "Public can read reviews for published prompts" on public.prompt_reviews for select to anon, authenticated
using (exists (select 1 from public.prompts p where p.id = prompt_id and p.published = true));
drop policy if exists "Signed-in users can create own reviews" on public.prompt_reviews;
create policy "Signed-in users can create own reviews" on public.prompt_reviews for insert to authenticated
with check (user_id = (select auth.uid()) and exists (select 1 from public.prompts p where p.id = prompt_id and p.published = true));
drop policy if exists "Users can update own reviews" on public.prompt_reviews;
create policy "Users can update own reviews" on public.prompt_reviews for update to authenticated
using (user_id = (select auth.uid())) with check (user_id = (select auth.uid()));
drop policy if exists "Users can delete own reviews" on public.prompt_reviews;
create policy "Users can delete own reviews" on public.prompt_reviews for delete to authenticated
using (user_id = (select auth.uid()));

drop policy if exists "Public can read replies for published prompts" on public.review_replies;
create policy "Public can read replies for published prompts" on public.review_replies for select to anon, authenticated
using (exists (select 1 from public.prompt_reviews r join public.prompts p on p.id = r.prompt_id where r.id = review_id and p.published = true));
drop policy if exists "Signed-in users can create own replies" on public.review_replies;
create policy "Signed-in users can create own replies" on public.review_replies for insert to authenticated
with check (user_id = (select auth.uid()) and exists (select 1 from public.prompt_reviews r join public.prompts p on p.id = r.prompt_id where r.id = review_id and p.published = true));
drop policy if exists "Users can update own replies" on public.review_replies;
create policy "Users can update own replies" on public.review_replies for update to authenticated
using (user_id = (select auth.uid())) with check (user_id = (select auth.uid()));
drop policy if exists "Users can delete own replies" on public.review_replies;
create policy "Users can delete own replies" on public.review_replies for delete to authenticated
using (user_id = (select auth.uid()));

drop policy if exists "Public can read review likes" on public.review_likes;
create policy "Public can read review likes" on public.review_likes for select to anon, authenticated
using (exists (select 1 from public.prompt_reviews r join public.prompts p on p.id = r.prompt_id where r.id = review_id and p.published = true));
drop policy if exists "Users can like reviews" on public.review_likes;
create policy "Users can like reviews" on public.review_likes for insert to authenticated
with check (user_id = (select auth.uid()));
drop policy if exists "Users can remove own review likes" on public.review_likes;
create policy "Users can remove own review likes" on public.review_likes for delete to authenticated
using (user_id = (select auth.uid()));

grant select on public.prompt_reviews, public.review_replies, public.review_likes to anon, authenticated;
grant insert, update, delete on public.prompt_reviews, public.review_replies, public.review_likes to authenticated;
