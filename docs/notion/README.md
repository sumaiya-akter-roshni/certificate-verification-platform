# API documentation for Notion

The pages in this folder are the API documentation for Notion (assignment point R3, [document 17](../17_Assignment_Requirements.md)). They are not written by hand: `node postman/notion-pages.mjs` makes them from the Postman collection (`postman/CertVerify.postman_collection.json`) and from sections 1, 5 and 6 of [document 05](../05_API_Design.md). Run it again after changing either one, and commit the pages with the change.

| Page | What is in it |
|---|---|
| `00-overview.md` | The general rules, status codes and error format, and a table of all 88 requests |
| `01-login-auth.md` to `10-refused-requests.md` | One page for each folder of the collection: each request, its body, an example answer and what its Postman test checks |

## Import into Notion

1. In Notion, open the page that should hold the documentation (or make a new one, for example "CertVerify API").
2. Open **Settings**, then **Import**, and choose **Text & Markdown**.
3. Choose all eleven `.md` files of this folder, but not this README. Notion makes one page for each file.
4. Move the ten folder pages under the overview page, in number order.
5. Press **Share**, then **Publish** or invite the teacher, and put the link in the report.

The pages hold only Postman variables such as `{{demoPassword}}` and `{{accessToken}}`. Never replace them with a real password, token or 2FA key in Notion.
