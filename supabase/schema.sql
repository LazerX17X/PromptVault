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
  or (auth.jwt() ->> 'email') = 'lestadgrabowski120@gmail.com'
);

drop policy if exists "Anyone can publish prompts" on public.prompts;
drop policy if exists "Anyone can submit prompts for review" on public.prompts;
create policy "Anyone can submit prompts for review"
on public.prompts for insert
to anon, authenticated
with check (
  published = false
  and char_length(trim(title)) between 1 and 200
  and char_length(trim(content)) between 1 and 50000
);

-- The administrator may also create unpublished drafts.
drop policy if exists "Only owner can insert prompts" on public.prompts;
create policy "Only owner can insert prompts"
on public.prompts for insert
to authenticated
with check ((auth.jwt() ->> 'email') = 'lestadgrabowski120@gmail.com');

drop policy if exists "Only owner can update prompts" on public.prompts;
create policy "Only owner can update prompts"
on public.prompts for update
to authenticated
using ((auth.jwt() ->> 'email') = 'lestadgrabowski120@gmail.com')
with check ((auth.jwt() ->> 'email') = 'lestadgrabowski120@gmail.com');

drop policy if exists "Only owner can delete prompts" on public.prompts;
create policy "Only owner can delete prompts"
on public.prompts for delete
to authenticated
using ((auth.jwt() ->> 'email') = 'lestadgrabowski120@gmail.com');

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

revoke all on function public.get_registered_user_count() from public;
grant execute on function public.get_registered_user_count() to anon, authenticated;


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
using ((auth.jwt() ->> 'email') = 'lestadgrabowski120@gmail.com');
revoke all on public.prompt_reports from public;
grant insert on public.prompt_reports to anon, authenticated;
grant select on public.prompt_reports to authenticated;
create index if not exists prompt_reports_prompt_created_idx
on public.prompt_reports (prompt_id, created_at desc);
