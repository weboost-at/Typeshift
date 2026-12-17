import { defineConfig } from 'vitepress'
import { withMermaid } from 'vitepress-plugin-mermaid'
import llmstxt from 'vitepress-plugin-llms'
import { readFileSync } from 'node:fs'
import { readdir, readFile, writeFile } from 'node:fs/promises'
import { join } from 'node:path'

const repository = 'https://github.com/weboost-at/Typeshift'
const site = 'https://weboost-at.github.io'
const description = 'Code-defined agents and toolsets for .NET on Microsoft.Extensions.AI'

// The site is built from main, which can be ahead of the newest package, so the nav bar and the LLM files name that
// package. Its version is the newest section of the changelog, which a release has before its tag (release.yml
// checks), so a build needs neither the tags nor the history
const version = readFileSync(new URL('../../CHANGELOG.md', import.meta.url), 'utf8').match(/^## \[(\d[^\]]*)\]/m)?.[1]
const describes = version
  ? `These docs describe the main branch, which can be ahead of the newest package, ${version}.`
  : 'These docs describe the main branch.'

// GitHub Pages serves a project site under the repository's name; the Pages workflow passes the real base
const base = process.env.DOCS_BASE ?? '/Typeshift/'

// The sidebar order is the reading order: the Introduction first, which takes a reader from nothing to an app that
// uses the library, then building agents, running them, their settings and storage, production, the concepts that
// explain the pages before them, and the reference.
// The Introduction has no `collapsed` key, so it is always open; the others start collapsed, and VitePress opens one
// when it holds the current page.
// A section a reader looks for has an entry of its own, after its page's entry: VitePress takes a page's first link
// for the previous and next links, so an entry before it would move the pager.
// docs/.vitepress/lint.mjs fails on a page the sidebar leaves out.
const sidebar = {
  '/guide/': [
    {
      text: 'Introduction',
      items: [
        { text: 'What is Typeshift?', link: '/guide/what-is-typeshift' },
        { text: 'Getting started', link: '/guide/getting-started' },
        { text: 'Using an agent in your app', link: '/guide/using-an-agent' },
        { text: 'Registration', link: '/guide/registration' },
        { text: 'The runtime', link: '/guide/registration#the-runtime' }
      ]
    },
    {
      text: 'Building agents',
      collapsed: true,
      items: [
        { text: 'Toolsets', link: '/guide/toolsets' },
        { text: 'Tool settings', link: '/guide/tool-settings' },
        { text: 'Agents', link: '/guide/defining-agents' },
        { text: 'Models and providers', link: '/guide/models' },
        { text: 'MCP servers', link: '/guide/mcp' },
        { text: 'Sub-agents and handoffs', link: '/guide/multi-agent' }
      ]
    },
    {
      text: 'Runs and conversations',
      collapsed: true,
      items: [
        { text: 'Running an agent', link: '/guide/running-agents' },
        { text: 'Testing an agent', link: '/guide/running-agents#testing-an-agent' },
        { text: 'Conversations', link: '/guide/conversations' },
        { text: 'Running on several instances', link: '/guide/conversations#running-on-several-instances' },
        { text: 'Compaction', link: '/guide/conversations#compaction' },
        { text: 'Approval and modes', link: '/guide/tool-approval' },
        { text: 'Plan and auto modes', link: '/guide/tool-approval#the-three-modes' },
        { text: 'Middleware and context', link: '/guide/middleware' },
        { text: 'Context providers', link: '/guide/middleware#context-providers' },
        { text: 'Serving a chat endpoint', link: '/guide/chat-endpoint' }
      ]
    },
    {
      text: 'Settings and storage',
      collapsed: true,
      items: [
        { text: 'Settings and stores', link: '/guide/settings-and-stores' },
        { text: 'Implementing a store', link: '/guide/implementing-a-store' }
      ]
    },
    {
      text: 'Production',
      collapsed: true,
      items: [
        { text: 'Before you ship', link: '/guide/what-is-typeshift#before-you-ship' },
        { text: 'Observability', link: '/guide/observability' },
        { text: 'Native AOT', link: '/guide/native-aot' }
      ]
    },
    {
      text: 'Concepts',
      collapsed: true,
      items: [
        { text: 'How Typeshift reads your code', link: '/guide/how-typeshift-reads-your-code' },
        { text: 'How a run works', link: '/guide/how-a-run-works' },
        { text: 'Performance', link: '/guide/performance' }
      ]
    },
    {
      text: 'Reference',
      collapsed: true,
      items: [
        { text: 'Builders', link: '/guide/builders' },
        { text: 'The AddTypeshift() chain', link: '/guide/registration#the-chain' },
        { text: 'AgentHost and generated members', link: '/guide/generated-members' },
        { text: 'Diagnostics', link: '/guide/diagnostics' },
        { text: 'Errors at run time', link: '/guide/diagnostics#errors-at-run-time' },
        { text: 'Glossary', link: '/guide/glossary' }
      ]
    },
    // Last, since VitePress takes these links for the pager too, and they leave the site
    {
      text: 'Samples and demos',
      collapsed: true,
      items: [
        { text: 'The demos', link: `${repository}/blob/main/demos/README.md` },
        { text: "The guide's code", link: `${repository}/tree/main/samples/Typeshift.Samples.Docs` }
      ]
    }
  ],
  '/contributing/': [
    {
      text: 'Contributing',
      items: [
        { text: 'Overview', link: '/contributing/' },
        { text: 'Architecture', link: '/contributing/architecture' },
        { text: 'Decisions', link: '/contributing/decisions' },
        { text: 'Status', link: '/contributing/status' },
        { text: 'Releasing', link: '/contributing/releasing' },
        { text: 'Writing the docs', link: '/contributing/writing' }
      ]
    }
  ]
}

// llms.txt lists each page once, so the entries for a section of a page stay out of it
const pagesOf = items =>
  items
    .filter(item => !item.link?.includes('#'))
    .map(item => (item.items ? { ...item, items: pagesOf(item.items) } : item))

export default withMermaid(
  defineConfig({
    title: 'Typeshift',
    description,
    base,
    // VitePress leaves head links alone, so they carry the base themselves
    head: [
      ['link', { rel: 'icon', type: 'image/svg+xml', href: `${base}brand/favicon.svg` }],
      ['link', { rel: 'icon', type: 'image/png', sizes: '32x32', href: `${base}brand/favicon-32.png` }],
      ['link', { rel: 'apple-touch-icon', href: `${base}brand/apple-touch-icon.png` }],
      ['meta', { property: 'og:type', content: 'website' }],
      ['meta', { property: 'og:site_name', content: 'Typeshift' }],
      ['meta', { property: 'og:image', content: `${site}${base}brand/logo-4x.png` }],
      ['meta', { name: 'twitter:card', content: 'summary' }]
    ],
    // A shared link shows the page's own title and description, not the site's
    transformPageData({ title, description: summary, relativePath, frontmatter }) {
      frontmatter.head ??= []
      frontmatter.head.push(
        ['meta', { property: 'og:title', content: title ? `${title} | Typeshift` : 'Typeshift' }],
        ['meta', { property: 'og:description', content: summary || description }],
        ['meta', { property: 'og:url', content: `${site}${base}${relativePath.replace(/(index)?\.md$/, '')}` }]
      )
    },
    sitemap: { hostname: `${site}${base}` },
    cleanUrls: true,
    // The Markdown copies keep the text of mdsnippets' source links. A page outside the guide has no copy, so a link
    // to one goes to its page of the site, and llms-full.txt sits above the guide that its pages' relative links
    // point into
    async buildEnd({ outDir }) {
      for (const file of await readdir(outDir, { recursive: true })) {
        if (!/\.(md|txt)$/.test(file)) continue

        const path = join(outDir, file)
        let text = (await readFile(path, 'utf8'))
          .replaceAll('\n\nsnippet source | anchor\n', '\n')
          .replace(/\]\(\.\.\/([^)#\s]*?)(?:index)?\.md(#[^)\s]*)?\)/g, `](${site}${base}$1$2)`)
        if (file === 'llms-full.txt') text = `> ${describes}\n\n${text.replaceAll('](./', `](${site}${base}guide/`)}`

        if (text.includes('](../')) throw new Error(`${file} still links out of the guide by a relative path`)

        await writeFile(path, text)
      }
    },
    lastUpdated: true,
    // The page templates are shown on the writing page, never served as pages
    srcExclude: ['**/templates/**'],
    markdown: {
      // mdsnippets names a fence after the file's extension
      languageAlias: { csproj: 'xml' }
    },
    themeConfig: {
      logo: { light: '/brand/mark.svg', dark: '/brand/mark-dark.svg', alt: 'Typeshift' },
      // Beside the name rather than in the menu, which has no room left below 1100px and is folded away on a phone
      siteTitle: version ? `Typeshift <span class="version">v${version}</span>` : 'Typeshift',
      nav: [
        { text: 'Guide', link: '/guide/getting-started', activeMatch: '/guide/' },
        { text: 'Diagnostics', link: '/guide/diagnostics' },
        { text: 'Contributing', link: '/contributing/', activeMatch: '/contributing/' },
        { text: 'Changelog', link: `${repository}/blob/main/CHANGELOG.md` },
        // As Marten and Wolverine do: the whole guide in one file, for a coding assistant's context
        { text: 'LLM Friendly Docs', link: `${site}${base}llms-full.txt` }
      ],
      sidebar,
      socialLinks: [{ icon: 'github', link: repository }],
      editLink: {
        pattern: `${repository}/edit/main/docs/:path`,
        text: 'Edit this page on GitHub'
      },
      // The contributing pages are for this repository: they stay searchable, ranked below the guide
      search: {
        provider: 'local',
        options: {
          miniSearch: {
            searchOptions: {
              boostDocument: id => (String(id).includes('/contributing/') ? 0.2 : 1)
            }
          }
        }
      },
      outline: { level: [2, 3], label: 'On this page' },
      // Nov 13, 2026 reads the same everywhere, 11/13/26 does not
      lastUpdated: { formatOptions: { dateStyle: 'medium' } },
      footer: {
        message: 'Released under the MIT License.'
      }
    },
    mermaid: {
      theme: 'neutral',
      look: 'handDrawn',
      // Mermaid 11's layout and label width: 12 lays flowcharts out with ELK and wraps labels at 120 pixels, which
      // cuts off the last line of a label that wraps twice
      layout: 'dagre',
      flowchart: { wrappingWidth: 200, minNodeWidth: 0 }
    },
    // Mermaid alone is a chunk of several megabytes, loaded only by pages with a diagram
    vite: {
      build: { chunkSizeWarningLimit: 4000 },
      // llms.txt, llms-full.txt and a .md copy of each guide page, for the coding assistants of the library's users;
      // the contributing pages are for this repository
      plugins: [
        llmstxt({
          domain: site,
          description: `${description}. ${describes}`,
          sidebar: { '/guide/': pagesOf(sidebar['/guide/']) },
          ignoreFiles: ['contributing/**']
        })
      ]
    }
  })
)
