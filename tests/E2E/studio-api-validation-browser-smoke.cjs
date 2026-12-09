const assert=require('node:assert/strict');
const {createHash}=require('node:crypto');

async function verifyStudioApiValidation(page) {
  const revisions='/api/projects/crm/revisions';
  let commits=0;
  const inspect=request=>{
    if(request.method()==='POST'&&new URL(request.url()).pathname===revisions) commits++;
  };
  page.on('request',inspect);
  try {
    await page.getByRole('button',{name:'JSON source',exact:true}).click();
    const json=page.getByRole('textbox',{name:'Canonical Business Definition',exact:true});
    const original=await json.inputValue();
    const changed=JSON.parse(original);
    changed.description='Bản nháp xác minh qua HTTP';
    await json.fill(JSON.stringify(changed,null,2));

    async function validateDraft(expectedHttp) {
      await page.getByRole('button',{name:'Features & rules',exact:true}).click();
      const designer=page.getByRole('region',{name:'API & validation designer',exact:true});
      const response=page.waitForResponse(r=>r.request().method()==='POST'&&new URL(r.url()).pathname===revisions+'/validate');
      await designer.getByRole('button',{name:'Validate contract',exact:true}).click();
      const actual=await response;
      assert.equal(actual.status(),expectedHttp);
      const request=actual.request().postDataJSON();
      assert.equal(request.digest,createHash('sha256').update(request.canonicalSnapshot,'utf8').digest('hex'));
      assert.equal(request.baseRevisionId,null);
      return {actual,designer,request};
    }
    const accepted=await validateDraft(200);
    assert.equal(JSON.parse(accepted.request.canonicalSnapshot).description,changed.description);
    await accepted.designer.getByText('Validation status: accepted',{exact:true}).waitFor();
    const headers={authorization:accepted.actual.request().headers().authorization};
    assert.equal((await page.request.get(new URL(revisions+'/head',page.url()).href,{headers})).status(),204);
    await page.getByRole('button',{name:'JSON source',exact:true}).click();
    changed.entities[0].fields[0].type='NoSuchType';
    await json.fill(JSON.stringify(changed,null,2));
    const rejected=await validateDraft(422);
    await rejected.designer.getByRole('alert').filter({hasText:'NoSuchType'}).waitFor();
    assert.equal((await page.request.get(new URL(revisions+'/head',page.url()).href,{headers})).status(),204);
    assert.equal(commits,0);
    await page.getByRole('button',{name:'JSON source',exact:true}).click();
    assert.match(await json.inputValue(),/NoSuchType/);
    await json.fill(original);
  } finally {page.off('request',inspect);}
  console.log('PASS: ST-04 Studio draft SHA-256, real read-only 200/422, no revision POST or new head.');
}
module.exports={verifyStudioApiValidation};
